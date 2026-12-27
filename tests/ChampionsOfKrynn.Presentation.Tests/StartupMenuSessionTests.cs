using ModernGoldBox.Presentation;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class StartupMenuSessionTests
{
    [Fact]
    public void ReturningFromActiveAdventurePreservesTrainingOptions()
    {
        var character = CreateCharacter(1, "Hero");
        var screen = CreateSession();
        screen.Party.Add(character);
        screen.GameLoop.TrainingMask = 0x7F;
        screen.BeginLoadedAdventure();

        screen.ReturnFromActiveAdventure(0x7F);

        Assert.Contains(
            screen.Options,
            option => option.Label == "Train Character");
        Assert.Contains(
            screen.Options,
            option => option.Label == "Knight Change Classes");
    }

    [Fact]
    public void DemoBypassesCharacterMenuAndCanReturnWithoutParty()
    {
        var session = CreateSession();

        session.BeginDemo();

        Assert.True(session.IsDemo);
        Assert.Empty(session.Party.Members);
        Assert.Equal(StartupMenuMode.Adventure, session.Mode);
        Assert.Equal(GameLoopPhase.Exploration, session.GameLoop.Phase);

        session.Party.Add(CreateCharacter(1, "Demo"));
        session.ReturnFromDemo();

        Assert.False(session.IsDemo);
        Assert.Empty(session.Party.Members);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
    }

    [Fact]
    public void DemoRunsAtGameSpeedNineAndEndsAtFour()
    {
        // fixmain.pas:107 sets gameDelay 9 for the demo; gameinit.pas:158
        // and 269 start a game, and reset it after the demo, at 4.
        var session = CreateSession();
        Assert.Equal(4, session.Camp.GetOrCreateKrynnWorld().GameDelay);

        session.BeginDemo();

        Assert.Equal(9, session.Camp.Options.GameDelay);
        Assert.Equal(9, session.Camp.GetOrCreateKrynnWorld().GameDelay);

        session.ReturnFromDemo();

        Assert.Equal(4, session.Camp.Options.GameDelay);
        Assert.Equal(4, session.Camp.GetOrCreateKrynnWorld().GameDelay);
    }

    [Fact]
    public void ALostDemoBattleLeavesTheDemoInExploration()
    {
        // eclvm.pas:GameLoop, lines 2082-2087: the demo's script goes on
        // after the battle; the loop never reaches the main menu.
        var session = CreateSession();
        session.BeginDemo();
        session.GameLoop.StartCombat();
        session.GameLoop.EnterPostCombat();

        session.CompletePostCombat(CombatOutcome.PlayerDefeat);

        Assert.True(session.IsDemo);
        Assert.Equal(GameLoopPhase.Exploration, session.GameLoop.Phase);
    }

    [Fact]
    public void MainMenuUsesSourceHotkeys()
    {
        var session = CreateSession(
            discoverPartySaves: () => ['C'],
            loadParty: _ => new CampSession(
                new Party([CreateCharacter(1, "Loaded")])));

        session.Type('L');

        Assert.Equal(
            StartupMenuMode.ChoosePartySave,
            session.Mode);
        session.Type('C');
        session.RunPendingWork();
        Assert.Equal(
            GameLoopPhase.MainMenu,
            session.GameLoop.Phase);
        Assert.Single(session.Party.Members);
        session.Type('V');
        Assert.Equal(
            StartupMenuMode.ChoosePartyMember,
            session.Mode);
        Assert.Equal(0, session.PartyPickActionSelection);
        session.MovePartyPickAction(1);
        Assert.Equal(1, session.PartyPickActionSelection);
    }

    [Fact]
    public void ExitConfirmationRemainsInlineAndDefaultsToNo()
    {
        var session = CreateSession();
        CreatePartyMember(session);

        ActivateAction(session, StartupMenuAction.Exit);

        Assert.Equal(
            StartupMenuMode.ConfirmExit,
            session.Mode);
        Assert.Equal(1, session.Selection);
        Assert.Equal(
            "Quit to DOS ",
            session.MainMenuConfirmationPrompt);
        Assert.Equal(
            ["Yes", "No"],
            session.DialogOptions);
        session.MoveSelection(-1);
        session.Activate();
        Assert.Equal(
            "Game NOT saved.  Quit anyway? ",
            session.MainMenuConfirmationPrompt);
        Assert.Equal(1, session.Selection);
        session.Type('N');
        Assert.Equal(
            StartupMenuMode.ChoosePartySaveSlot,
            session.Mode);
    }

    [Fact]
    public void CreationRequiresSaveButDoesNotJoinParty()
    {
        var saves = new List<string>();
        var session = CreateSession(
            saveCharacter: (character, stem, overwrite) =>
            {
                saves.Add(stem);
                return $"{stem}.who";
            });

        session.BeginCharacterCreation();
        CompleteHumanFighter(session);

        Assert.Single(saves);
        Assert.Equal("ARIN", saves[0]);
        Assert.Empty(session.Party.Members);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
        Assert.Empty(session.Status);
    }

    [Fact]
    public void ChangedAppearanceSavesThroughRealCharacterFiles()
    {
        // saveload.pas:383-393: a name already saved asks to overwrite, and No asks for a new file name.
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"krynn-appearance-{Guid.NewGuid():N}");
        try
        {
            var saves = new CreatedCharacterSaveService(directory);
            var session = CreateSession(
                saveCharacter: saves.Save,
                deleteCharacter: saves.Delete);
            session.BeginCharacterCreation();
            var screen = MoveToName(session);
            Press(screen, "APPEAR\r");
            // Parts, Head, Next, Keep, Exit, Exit, then "Is this icon ok?" and "save character?".
            Press(screen, "PHNKEE\r\r");

            Assert.True(File.Exists(
                Path.Combine(directory, "APPEAR.cok-character.json")));
            Assert.Empty(session.Party.Members);
            Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
            var reader = new CharacterSaveReader();
            var saved = reader.Read(
                directory,
                "APPEAR",
                new(99),
                index => new(index + 1_000));

            var retry = CreateSession(
                saveCharacter: saves.Save,
                deleteCharacter: saves.Delete);
            retry.BeginCharacterCreation();
            var again = MoveToName(retry);
            Press(again, "APPEAR\rE\r\r");
            Assert.Equal(StartupMenuMode.CharacterCreation, retry.Mode);
            Press(again, "NOTHER\r");

            Assert.Equal(StartupMenuMode.MainMenu, retry.Mode);
            var other = reader.Read(directory, "OTHER", new(100), index => new(index + 2_000));
            Assert.Equal("OTHER", other.Identity.Name);
            Assert.NotEqual(saved.Appearance.IconHead, other.Appearance.IconHead);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void ANameWithNoFileNameIsAskedAgain()
    {
        var session = CreateSession();

        session.BeginCharacterCreation();
        var screen = MoveToName(session);
        Press(screen, "!\r");

        Assert.True(screen.TakesText);
        Assert.Equal(StartupMenuMode.CharacterCreation, session.Mode);
    }

    [Fact]
    public void CancelingCreationReturnsToMainMenuWithoutPartyMember()
    {
        var session = CreateSession();

        session.BeginCharacterCreation();
        CancelCreation(session);

        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
        Assert.Null(session.PartyScreen);
        Assert.Empty(session.Party.Members);
    }

    [Fact]
    public void AddAndViewSavedCharacterAreWired()
    {
        var imported = CreateCharacter(9, "Tika");
        var session = CreateSession(
            discoverCharacters: () => ["TIKA"],
            addCharacter: (party, stem) =>
            {
                party.Add(imported);
                party.Select(imported.Identity.Id);
                return PartyAdditionFailure.None;
            });

        ActivateAction(session, StartupMenuAction.AddCharacter);
        Assert.Equal(
            StartupMenuMode.ChooseSavedCharacter,
            session.Mode);
        session.Activate();

        Assert.Single(session.Party.Members);
        Assert.Equal(
            StartupMenuMode.ChooseSavedCharacter,
            session.Mode);
        Assert.Equal("* TIKA", session.DialogOptions[0]);
        session.Type('E');
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        ActivateAction(session, StartupMenuAction.ViewCharacter);
        session.Activate();

        Assert.Equal(StartupMenuMode.ViewCharacter, session.Mode);
        Assert.Same(imported, session.SelectedCharacter);
        Assert.NotNull(session.CharacterView);
        Assert.Same(imported, session.CharacterView.Character);
        var offer = session.CharacterView.SheetOffer;
        Assert.False(offer.HasItems || offer.HasSpells || offer.HasMoney || offer.CanHeal || offer.CanCure);
    }

    // PORT DEFECT (user request, as DKK, 2026-12-23): a character already in the party is listed with '*' and cannot be added again.
    [Fact]
    public void ASavedCharacterAlreadyInThePartyIsMarkedAndNotAddedAgain()
    {
        var inParty = CreateCharacter(9, "Tika");
        var added = 0;
        var session = CreateSession(
            discoverCharacters: () => ["TIKA", "CARAMON"],
            savedCharacterDisplayName: stem => stem == "TIKA" ? "Tika" : "Caramon",
            addCharacter: (party, stem) =>
            {
                added++;
                return PartyAdditionFailure.None;
            });
        session.Party.Add(inParty);
        session.Party.Select(inParty.Identity.Id);

        ActivateAction(session, StartupMenuAction.AddCharacter);

        Assert.Equal(["* Tika", "Caramon"], session.DialogOptions);
        session.Activate();
        Assert.Equal(0, added);
        Assert.Single(session.Party.Members);
    }

    [Fact]
    public void ViewExitHotkeyReturnsToTheMainMenu()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: the loop ends on
        // the 'E' hotkey without Enter.
        var imported = CreateCharacter(9, "Tika");
        var session = CreateSession(
            discoverCharacters: () => ["TIKA"],
            addCharacter: (party, stem) =>
            {
                party.Add(imported);
                party.Select(imported.Identity.Id);
                return PartyAdditionFailure.None;
            });
        ActivateAction(session, StartupMenuAction.AddCharacter);
        session.Activate();
        session.Type('E');
        ActivateAction(session, StartupMenuAction.ViewCharacter);
        session.Activate();
        Assert.Equal(StartupMenuMode.ViewCharacter, session.Mode);

        session.CharacterView!.Press("E");
        session.ViewAnswered();

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
    }

    [Fact]
    public void LoadAndSavePartyUseRequestedSlots()
    {
        var loaded = new CampSession(
            new Party([CreateCharacter(1, "Loaded")]));
        char? savedSlot = null;
        var session = CreateSession(
            saveParty: (party, slot, overwrite) =>
            {
                savedSlot = slot;
                return $"SAVGAM{slot}.COK";
            },
            discoverPartySaves: () => ['C'],
            loadParty: slot => loaded);

        ActivateAction(session, StartupMenuAction.LoadSavedGame);
        session.Activate();

        // saveload.pas:656-657: the notice is up before the save is read.
        Assert.Equal(PleaseWaitStep.LoadingText, session.PleaseWait.Text);
        Assert.NotSame(loaded, session.Camp);
        Assert.True(session.RunPendingWork());
        Assert.Null(session.PleaseWait.Text);
        Assert.Same(loaded.Party, session.Party);
        Assert.Same(loaded, session.Camp);

        ActivateAction(session, StartupMenuAction.SaveCurrentGame);
        session.MoveSelection(1);
        session.Activate();

        // saveload.pas:791-792: the notice is up before the files are
        // written.
        Assert.Equal(PleaseWaitStep.SavingText, session.PleaseWait.Text);
        Assert.Null(savedSlot);
        Assert.True(session.RunPendingWork());
        Assert.Null(session.PleaseWait.Text);
        Assert.False(session.RunPendingWork());
        Assert.Equal('B', savedSlot);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
    }

    [Fact]
    public void SaveConflictsOfferOverwriteOrAReplacementCharacterStem()
    {
        var partyOverwrite = false;
        var creationSaved = false;
        var session = CreateSession(
            saveCharacter: (character, stem, overwrite) =>
            {
                if (!creationSaved || stem == "RENAMED" || overwrite)
                {
                    creationSaved = true;
                    return $"{stem}.who";
                }
                throw new CharacterSaveConflictException("Exists.");
            },
            saveParty: (party, slot, overwrite) =>
            {
                partyOverwrite |= overwrite;
                return overwrite
                    ? $"SAVGAM{slot}.COK"
                    : throw new PartySaveConflictException("Exists.");
            });
        CreatePartyMember(session);

        ActivateAction(session, StartupMenuAction.SaveCurrentGame);
        session.Activate();
        session.RunPendingWork();
        Assert.True(partyOverwrite);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);

        session.BeginCharacterCreation();
        CancelCreation(session);
        ActivateAction(session, StartupMenuAction.RemoveCharacter);
        session.Activate();
        Assert.Equal(
            StartupMenuMode.ConfirmCharacterSaveOverwrite,
            session.Mode);

        session.Activate();
        foreach (var character in "RENAMED")
        {
            session.Type(character);
        }
        session.Activate();

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Empty(session.Party.Members);
    }

    [Fact]
    public void RemoveSavesCharacterAndDropDeletesCharacter()
    {
        var saved = new List<Character>();
        var deleted = new List<Character>();
        var session = CreateSession(
            saveCharacter: (character, stem, overwrite) =>
            {
                saved.Add(character);
                return $"{stem}.who";
            },
            deleteCharacter: (character, stem) =>
                deleted.Add(character));
        CreatePartyMember(session);
        var removed = session.Party.Current!;
        saved.Clear();

        ActivateAction(session, StartupMenuAction.RemoveCharacter);
        session.Activate();

        Assert.Empty(session.Party.Members);
        Assert.Same(removed, Assert.Single(saved));

        saved.Clear();
        CreatePartyMember(session, "SECOND");
        var dropped = session.Party.Current!;
        ActivateAction(session, StartupMenuAction.DropCharacter);
        session.Activate();
        Assert.Equal(
            StartupMenuMode.ConfirmDrop,
            session.Mode);
        Assert.Equal(1, session.Selection);
        Assert.StartsWith(
            "Drop SECOND forever?",
            session.MainMenuConfirmationPrompt);
        session.MoveSelection(-1);
        session.Activate();
        Assert.Equal(1, session.Selection);
        Assert.Equal(
            "Are you sure? ",
            session.MainMenuConfirmationPrompt);
        session.MoveSelection(-1);
        session.Activate();

        Assert.Empty(session.Party.Members);
        Assert.Same(dropped, Assert.Single(deleted));
    }

    [Fact]
    public void ModificationCanAdjustAndKeepEligibleCharacter()
    {
        var session = CreateSession();
        CreatePartyMember(session);
        var character = session.Party.Current!;
        var hp = character.MaximumHitPoints;

        ActivateAction(session, StartupMenuAction.ModifyCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.ModifyCharacter);

        // Up from Strength is the hit points, and again the name.
        screen.PressKey(Up, true);
        Press(screen, "A");
        screen.PressKey(Up, true);
        Press(screen, "XASQ!");
        screen.PressKey(Down, true);
        Press(screen, "K");

        Assert.Equal(hp + 1, character.MaximumHitPoints);
        // chargen.pas:978-985: the name grows by a space when the cursor passes its end.
        Assert.Equal("XASQ! ", character.Identity.Name);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(1, character.Runtime.Modified);
    }

    [Fact]
    public void EscapeInTheNameFieldAbandonsTheChanges()
    {
        // User, 2026-12-27: CoK chargen.pas:940-1100 for both games.
        var session = CreateSession();
        CreatePartyMember(session);
        var character = session.Party.Current!;
        var hp = character.MaximumHitPoints;
        ActivateAction(session, StartupMenuAction.ModifyCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.ModifyCharacter);

        screen.PressKey(Up, true);
        Press(screen, "A");
        screen.PressKey(Up, true);
        Press(screen, "Z\u001b");

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(hp, character.MaximumHitPoints);
        Assert.Equal("ARIN", character.Identity.Name);
    }

    [Fact]
    public void ArrowsMoveTheNameCursorAndEnterLeavesTheField()
    {
        // User, 2026-12-27: Left and Right move the cursor (both sources ignore them); Enter moves on (CoK).
        var session = CreateSession();
        CreatePartyMember(session);
        var character = session.Party.Current!;
        ActivateAction(session, StartupMenuAction.ModifyCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.ModifyCharacter);

        screen.PressKey(Up, true);
        screen.PressKey(Up, true);
        screen.PressKey(Left, true);
        Press(screen, "M\r");
        Assert.False(screen.TakesText);
        Press(screen, "K");

        Assert.Equal("ARIM ", character.Identity.Name);
    }

    [Fact]
    public void ModificationRecalculatesEquipmentStats()
    {
        // chargen.pas:1111-1126 ModifyCharacterMenu runs RecalcStats;
        // charhlp.pas:723-726: with no primary weapon thac0Adj is
        // thac0Base plus the Strength to-hit adjustment.
        var session = CreateSession(baseItems: new BaseItemCatalog([]));
        CreatePartyMember(session);
        var character = session.Party.Current!;

        ActivateAction(session, StartupMenuAction.ModifyCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.ModifyCharacter);
        character.Runtime.AdjustedThac0 = 99;
        Press(screen, "K");

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(
            character.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(character),
            (int)character.Runtime.AdjustedThac0!);
    }

    [Fact]
    public void TrainingAndPromotionActionsUseCoreServices()
    {
        var session = CreateSession();
        CreatePartyMember(session);
        session.GameLoop.TrainingMask = 0xff;
        var fighter = session.Party.Current!;
        fighter.Progression.Experience = 50_000;
        var level = fighter.Progression.ClassLevels[2];

        ActivateAction(session, StartupMenuAction.TrainCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.Training);
        screen.PressKey('Y', false);
        screen.Advance(60_000);
        Assert.Equal(level + 1, fighter.Progression.ClassLevels[2]);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Null(session.PartyScreen);

        var knight = CreateKnight();
        session = CreateSession(
            discoverCharacters: () => ["KNIGHT"],
            addCharacter: (party, stem) =>
            {
                party.Add(knight);
                party.Select(knight.Identity.Id);
                return PartyAdditionFailure.None;
            });
        ActivateAction(session, StartupMenuAction.AddCharacter);
        session.Activate();
        session.Type('E');
        session.GameLoop.TrainingMask = 0xff;

        ActivateAction(
            session,
            StartupMenuAction.ChangeKnightClass);
        session.Activate();
        // "Change" is the first word of a petition that qualifies (chargen.pas:1975).
        OpenPartyScreen(session, StartupMenuMode.KnightOrder).PressKey('C', false);

        Assert.Equal(2, knight.Identity.KnightOrder);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
    }

    [Fact]
    public void AKnightWhoDoesNotQualifyIsOfferedExitAlone()
    {
        // chargen.pas:1943-1953 (CoK); user decision 2026-12-27 keeps this in both games.
        var session = CreateSession();
        var knight = CreateKnight();
        knight.Abilities[Ability.Wisdom] = knight.Abilities[Ability.Wisdom].With(_w => { _w.Base = 3; });
        session.Party.Add(knight);
        session.Party.Select(knight.Identity.Id);
        session.GameLoop.TrainingMask = 0xff;

        ActivateAction(session, StartupMenuAction.ChangeKnightClass);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.KnightOrder);
        screen.PressKey('C', false);
        Assert.Equal(StartupMenuMode.KnightOrder, session.Mode);
        screen.PressKey('E', false);

        Assert.Equal(1, knight.Identity.KnightOrder);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
    }

    [Fact]
    public void ATrainingRefusalStaysForTheMessageDelay()
    {
        // chargen.pas:1761-1763: the message is printed and waited on.
        var session = CreateSession();
        CreatePartyMember(session);
        session.GameLoop.TrainingMask = 0xff;
        session.Party.Current!.Progression.Experience = 0;

        ActivateAction(session, StartupMenuAction.TrainCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.Training);
        Assert.Equal(StartupMenuMode.Training, session.Mode);
        screen.Advance(60_000);

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
    }

    [Fact]
    public void TrainingAMageAsksForANewSpellUntilOneIsChosen()
    {
        // chargen.pas:1811-1816: SpellMenu(4, 4, ...) repeats until a
        // spell is chosen (spellsKnown set) or the list is empty, so
        // Escape (menucore.pas:272-276) cannot leave it.
        var session = CreateSession();
        var mage = CreateMage();
        session.Party.Add(mage);
        session.Party.Select(mage.Identity.Id);
        session.GameLoop.TrainingMask = 0xff;
        mage.Progression.Experience = 500_000;

        ActivateAction(session, StartupMenuAction.TrainCharacter);
        session.Activate();
        var screen = OpenPartyScreen(session, StartupMenuMode.Training);
        screen.PressKey('Y', false);
        screen.Advance(60_000);

        Assert.Equal(StartupMenuMode.ChooseLevelUpSpell, session.Mode);
        var menu = session.LevelUpSpellMenu!;
        Assert.Equal("Learn", menu.Commands.Text[..5]);

        session.Cancel();
        Assert.Equal(StartupMenuMode.ChooseLevelUpSpell, session.Mode);
        session.MoveSelection(-1);

        var chosen = menu.HighlightedSpell;
        Assert.False(mage.Spells.Known[chosen.ChampionsNumber - 1]);
        session.Activate();

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Null(session.LevelUpSpellMenu);
        Assert.True(mage.Spells.Known[chosen.ChampionsNumber - 1]);
    }

    [Fact]
    public void BeginAdventuringTransitionsTheGameLoop()
    {
        var session = CreateSession();
        CreatePartyMember(session);

        ActivateAction(session, StartupMenuAction.BeginAdventuring);

        Assert.Equal(GameLoopPhase.Exploration, session.GameLoop.Phase);
        Assert.Equal(StartupMenuMode.Adventure, session.Mode);
    }

    [Fact]
    public void DestroyedPartyReturnsToEmptyMenuAndCanLoadOrCreate()
    {
        // EclVm.GameLoop, eclvm.pas:2144-2152; fixmain.pas:131-135;
        // GameInit.ResetGameState, gameinit.pas:240-246, 266-274.
        var saved = new CampSession(new Party([CreateCharacter(2, "Saved")]));
        var session = CreateSession(
            discoverPartySaves: () => ['A'],
            loadParty: _ => saved);
        session.Party.Add(CreateCharacter(1, "Fallen"));
        var oldParty = session.Party;
        var oldCamp = session.Camp;
        oldCamp.RestoreWorldState(new KrynnWorldState());
        ActivateAction(session, StartupMenuAction.BeginAdventuring);
        session.GameLoop.StartCombat();
        session.GameLoop.EnterPostCombat();
        session.GameLoop.TrainingMask = 7;

        session.CompletePostCombat(CombatOutcome.PlayerDefeat);

        Assert.False(session.ExitRequested);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
        Assert.Empty(oldParty.Members);
        Assert.Empty(session.Party.Members);
        Assert.NotSame(oldCamp, session.Camp);
        Assert.Null(session.Camp.WorldState);
        Assert.Equal(0, session.GameLoop.TrainingMask);
        ActivateAction(session, StartupMenuAction.CreateCharacter);
        CancelCreation(session);
        ActivateAction(session, StartupMenuAction.LoadSavedGame);
        session.Activate();
        session.RunPendingWork();
        Assert.Same(saved, session.Camp);
        Assert.Single(session.Party.Members);
    }

    [Fact]
    public void DefeatedDemoStillReturnsThroughDemoReset()
    {
        var session = CreateSession();
        session.BeginDemo();
        session.Party.Add(CreateCharacter(1, "Demo"));
        session.GameLoop.StartCombat();
        session.GameLoop.EnterPostCombat();

        session.CompletePostCombat(CombatOutcome.PlayerDefeat);
        Assert.True(session.IsDemo);
        session.ReturnFromDemo();

        Assert.False(session.IsDemo);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
        Assert.Empty(session.Party.Members);
        Assert.False(session.ExitRequested);
    }

    private static StartupMenuSession CreateSession(
        Func<Character, string, bool, string>? saveCharacter = null,
        Action<Character, string>? deleteCharacter = null,
        Func<IReadOnlyList<string>>? discoverCharacters = null,
        Func<Party, string, PartyAdditionFailure>? addCharacter = null,
        Func<CampSession, char, bool, string>? saveParty = null,
        Func<IReadOnlyList<char>>? discoverPartySaves = null,
        Func<char, CampSession>? loadParty = null,
        BaseItemCatalog? baseItems = null,
        Func<string, string>? savedCharacterDisplayName = null)
    {
        var last = new System.Runtime.CompilerServices.StrongBox<Character?>();
        var session = new StartupMenuSession(
            new FixedRandom(),
            new(
                (character, stem, overwrite) =>
                {
                    var path = saveCharacter is null ? $"{stem}.who" : saveCharacter(character, stem, overwrite);
                    last.Value = character;
                    return path;
                },
                deleteCharacter ?? ((character, stem) => { }),
                discoverCharacters ?? (() => []),
                addCharacter ?? ((party, stem) => PartyAdditionFailure.None),
                saveParty ??
                    ((party, slot, overwrite) => $"SAVGAM{slot}.COK"),
                discoverPartySaves ?? (() => []),
                loadParty ??
                    (slot => new CampSession(new Party())),
                SavedCharacterDisplayName: savedCharacterDisplayName),
            baseItems);
        LastSaved.Add(session, last);
        return session;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<
        StartupMenuSession, System.Runtime.CompilerServices.StrongBox<Character?>> LastSaved = [];

    private const char Up = (char)72;
    private const char Down = (char)80;
    private const char Left = (char)75;

    private static void Press(PartyScreenSession screen, string keys)
    {
        foreach (var key in keys)
        {
            screen.PressKey(key, false);
        }
    }

    private static void CancelCreation(StartupMenuSession session) =>
        Press(OpenPartyScreen(session, StartupMenuMode.CharacterCreation), "\u001b");

    // A Human Fighter, male, of the first alignment, the first roll kept.
    private static PartyScreenSession MoveToName(StartupMenuSession session)
    {
        var screen = OpenPartyScreen(session, StartupMenuMode.CharacterCreation);
        for (var row = 0; row < 6; row++)
        {
            screen.PressKey(Down, true);
        }
        Press(screen, "\r\r");
        screen.PressKey(Down, true);
        Press(screen, "\r\rN");
        Assert.True(screen.TakesText);
        return screen;
    }

    // The name, the icon as it is, and the save.
    private static void CompleteHumanFighter(StartupMenuSession session, string name = "ARIN") =>
        Press(MoveToName(session), name + "\rE\r\r");

    private static void CreatePartyMember(
        StartupMenuSession session,
        string name = "ARIN")
    {
        session.BeginCharacterCreation();
        CompleteHumanFighter(session, name);
        // Creation saves without joining the party; the test joins what was saved.
        Assert.True(LastSaved.TryGetValue(session, out var last));
        var made = last.Value!;
        session.Party.Add(made);
        session.Party.Select(made.Identity.Id);
    }

    // The host opens the shared screen on its canvas.
    private static PartyScreenSession OpenPartyScreen(StartupMenuSession session, StartupMenuMode mode)
    {
        Assert.Equal(mode, session.Mode);
        var screen = session.PartyScreen!;
        screen.Open(CharacterViewKeys.Font(), new IndexedCanvas(320, 200));
        return screen;
    }

    private static void ActivateAction(
        StartupMenuSession session,
        StartupMenuAction action)
    {
        var index = session.Options
            .Select((option, position) => (option, position))
            .Single(pair => pair.option.Action == action)
            .position;
        session.MoveSelection(index - session.Selection);
        session.Activate();
    }

    private static Character CreateCharacter(
        int id,
        string name) =>
        new(
            new(new CharacterId(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new SpellbookState());

    private static Character CreateMage()
    {
        var character = new CharacterCreationService().Create(
            new(
                new(7),
                "Mage",
                Race.Human,
                CharacterClass.Mage,
                0,
                0,
                0,
                new(1)),
            new FixedRandom());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] =
                character.Abilities[ability].With(_w => {
                    _w.Base = 18;
                    _w.Current = 18;
                 });
        }
        return character;
    }

    private static Character CreateKnight()
    {
        var character = new CharacterCreationService().Create(
            new(
                new(1),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0,
                0,
                new(1)),
            new FixedRandom());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] =
                character.Abilities[ability].With(_w => {
                    _w.Base = 18;
                    _w.Current = 18;
                 });
        }
        character.Progression.SetClassLevel(7, 3);
        character.Progression.Experience = 12_000;
        return character;
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive)
        {
            var value = Math.Clamp(
                3,
                minimumInclusive,
                maximumInclusive);
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
