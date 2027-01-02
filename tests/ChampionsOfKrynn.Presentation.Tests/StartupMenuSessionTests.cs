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
        var session = CreateSession();
        session.Party.Add(CreateCharacter(1, "Hero"));
        session.Party.Select(new CharacterId(1));
        session.GameLoop.TrainingMask = 0x7F;
        session.BeginLoadedAdventure();

        session.ReturnFromActiveAdventure(0x7F);

        // Train is on the list again, and picks a member for the shared training screen.
        Choose(session, "Train Character");
        Press(Menu(session), "\r");
        Assert.Equal(StartupMenuMode.Training, session.Mode);
    }

    // chargen.pas:147 and 237-243: J switches "Free training" on and off, which puts Train on the list outside a hall; the
    // port takes it in developer mode.
    [Theory]
    [InlineData(false, 1, StartupMenuMode.ViewCharacter)]
    [InlineData(true, 1, StartupMenuMode.Training)]
    [InlineData(true, 2, StartupMenuMode.ViewCharacter)]
    public void JSwitchesFreeTrainingInDeveloperMode(bool developer, int presses, StartupMenuMode fourthRow)
    {
        var session = CreateSession();
        session.DeveloperUnlocked = developer;
        session.Party.Add(CreateCharacter(1, "Hero"));
        session.Party.Select(new CharacterId(1));
        var menu = Menu(session);

        for (var press = 0; press < presses; press++)
        {
            Press(menu, "J");
            menu.Advance(60_000);
        }

        // The fourth row is Train Character with free training on, else View Character; then pick the member.
        for (var row = 0; row < 3; row++)
        {
            menu.PressKey(Down, true);
        }
        Press(menu, "\r\r");

        Assert.Equal(fourthRow, session.Mode);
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

    // DECIDED (user, 2026-12-27; compare/chargen.md PM-6): no first-letter shortcuts, as neither original has them.
    // chargen.pas:InitMouseJoystick (CoK 1995-2147): the mouse's state turns it over, and "disable both" turns it off.
    [Fact]
    public void InitializeMouseTurnsTheMouseOffAndOn()
    {
        var on = true;
        var session = new StartupMenuSession(new FixedRandom(), new(
            (_, _, _) => "", (_, _) => { }, () => [], (_, _) => PartyAdditionFailure.None, (_, _, _) => "", () => [],
            _ => new CampSession(new Party()), MouseOn: () => on, SwitchMouse: value => on = value));

        Choose(session, "Initialize Mouse/Joystick");
        var menu = Menu(session);
        Press(menu, "\r");
        Assert.False(on);
        // The cursor stays on the first row, which now reads "mouse off".
        Press(menu, "\r");
        Assert.True(on);
        menu.PressKey(Down, true);
        Press(menu, "\r");
        Assert.False(on);
    }

    [Fact]
    public void LettersDoNotPickEntries()
    {
        var session = CreateSession();

        Press(Menu(session), "CALI");

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.False(session.ExitRequested);
    }

    // PM-1: DKK chargen.pas:241-246 for both games: No to "quit anyway?" saves, and the game ends either way.
    [Fact]
    public void ExitWithAnUnsavedPartySavesOnNoAndThenEnds()
    {
        char? saved = null;
        var session = CreateSession(saveParty: (_, slot, _) =>
        {
            saved = slot;
            return $"SAVGAM{slot}.COK";
        });
        CreatePartyMember(session);

        // Escape asks to exit; the questions default to No.
        var menu = Menu(session);
        menu.PressKey((char)27, false);
        Press(menu, "\r");
        Assert.False(session.ExitRequested);

        Choose(session, "Exit to DOS");
        Press(menu, "Y");
        Press(menu, "N");
        Press(menu, "B");
        menu.Advance(0);

        Assert.Equal('B', saved);
        Assert.True(session.ExitRequested);
    }

    // PM-2: a party emptied by Drop resets the game (DKK chargen.pas:252-257), in both games.
    [Fact]
    public void DroppingTheLastMemberResetsTheGame()
    {
        var session = CreateSession();
        CreatePartyMember(session);
        session.Camp.RestoreWorldState(new KrynnWorldState());
        var oldCamp = session.Camp;
        session.GameLoop.TrainingMask = 7;

        Choose(session, "Drop Character");
        var menu = Menu(session);
        Press(menu, "\rYY");
        menu.Advance(60_000);

        Assert.Empty(session.Party.Members);
        Assert.NotSame(oldCamp, session.Camp);
        Assert.Null(session.Camp.WorldState);
        Assert.Equal(0, session.GameLoop.TrainingMask);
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

        Choose(session, "Create New Character");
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
            Choose(session, "Create New Character");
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
            Choose(retry, "Create New Character");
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

        Choose(session, "Create New Character");
        var screen = MoveToName(session);
        Press(screen, "!\r");

        Assert.True(screen.TakesText);
        Assert.Equal(StartupMenuMode.CharacterCreation, session.Mode);
    }

    // The host advances the menu in the same update that gave it the key.
    [Fact]
    public void AdvancingTheMenuAfterItAskedForCreationAsksOnlyOnce()
    {
        var session = CreateSession();
        var menu = Menu(session);

        Choose(session, "Create New Character");
        menu.Advance(16);

        Assert.Equal(StartupMenuMode.CharacterCreation, session.Mode);

        // The menu asks again once it has been resumed.
        CancelCreation(session);
        menu = Menu(session);
        Choose(session, "Create New Character");
        menu.Advance(16);

        Assert.Equal(StartupMenuMode.CharacterCreation, session.Mode);
    }

    [Fact]
    public void CancelingCreationReturnsToMainMenuWithoutPartyMember()
    {
        var session = CreateSession();

        Choose(session, "Create New Character");
        CancelCreation(session);

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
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

        Choose(session, "Add Character to Party");
        Press(Menu(session), "\r");
        Assert.Single(session.Party.Members);
        Press(Menu(session), "E");
        Choose(session, "View Character");
        Press(Menu(session), "\r");

        Assert.Equal(StartupMenuMode.ViewCharacter, session.Mode);
        Assert.Null(session.PartyScreen);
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

        Choose(session, "Add Character to Party");

        // The cursor is on Tika, marked: Enter does nothing; the next row adds.
        var menu = Menu(session);
        Press(menu, "\r");
        Assert.Equal(0, added);
        menu.PressKey(Down, true);
        Press(menu, "\r");
        Assert.Equal(1, added);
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
        Choose(session, "Add Character to Party");
        Press(Menu(session), "\rE");
        Choose(session, "View Character");
        Press(Menu(session), "\r");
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
        loaded.Party.Select(new CharacterId(1));
        char? savedSlot = null;
        var session = CreateSession(
            saveParty: (party, slot, overwrite) =>
            {
                savedSlot = slot;
                return $"SAVGAM{slot}.COK";
            },
            discoverPartySaves: () => ['C'],
            loadParty: slot => loaded);

        Choose(session, "Load Saved Game");
        var menu = Menu(session);
        Press(menu, "C");

        // saveload.pas:656-657: the notice is up before the save is read.
        Assert.NotSame(loaded, session.Camp);
        menu.Advance(0);
        Assert.Same(loaded.Party, session.Party);
        Assert.Same(loaded, session.Camp);

        Choose(session, "Save Current Game");
        Press(menu, "B");

        // saveload.pas:791-792: the notice is up before the files are written.
        Assert.Null(savedSlot);
        menu.Advance(0);
        Assert.Equal('B', savedSlot);
        Assert.True(session.Camp.RecentlySaved);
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

        Choose(session, "Save Current Game");
        var menu = Menu(session);
        Press(menu, "A");
        menu.Advance(0);
        Assert.True(partyOverwrite);

        // saveload.pas:383-393: No to "overwrite ARIN? " asks for a new file name.
        Choose(session, "Remove Character from Party");
        Press(menu, "\rN");
        Assert.True(menu.TakesText);
        Press(menu, "RENAMED\r");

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

        Choose(session, "Remove Character from Party");
        Press(Menu(session), "\r");

        Assert.Empty(session.Party.Members);
        Assert.Same(removed, Assert.Single(saved));

        CreatePartyMember(session, "SECOND");
        var dropped = session.Party.Current!;
        Choose(session, "Drop Character");
        var menu = Menu(session);
        // "drop SECOND forever " and "Are you sure? " both default to No.
        Press(menu, "\r\r");
        menu.Advance(60_000);
        Assert.Single(session.Party.Members);

        Choose(session, "Drop Character");
        Press(menu, "\rYY");
        menu.Advance(60_000);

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

        Choose(session, "Modify Character");
        Press(Menu(session), "\r");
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
        Choose(session, "Modify Character");
        Press(Menu(session), "\r");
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
        Choose(session, "Modify Character");
        Press(Menu(session), "\r");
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

        Choose(session, "Modify Character");
        Press(Menu(session), "\r");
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

        Choose(session, "Train Character");
        Press(Menu(session), "\r");
        var screen = OpenPartyScreen(session, StartupMenuMode.Training);
        screen.PressKey('Y', false);
        screen.Advance(60_000);
        Assert.Equal(level + 1, fighter.Progression.ClassLevels[2]);
        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);

        var knight = CreateKnight();
        session = CreateSession(
            discoverCharacters: () => ["KNIGHT"],
            addCharacter: (party, stem) =>
            {
                party.Add(knight);
                party.Select(knight.Identity.Id);
                return PartyAdditionFailure.None;
            });
        Choose(session, "Add Character to Party");
        Press(Menu(session), "\rE");
        session.GameLoop.TrainingMask = 0xff;

        Choose(session, "Knight Change Order");
        Press(Menu(session), "\r");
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

        Choose(session, "Knight Change Order");
        Press(Menu(session), "\r");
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

        Choose(session, "Train Character");
        Press(Menu(session), "\r");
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

        Choose(session, "Train Character");
        Press(Menu(session), "\r");
        var screen = OpenPartyScreen(session, StartupMenuMode.Training);
        screen.PressKey('Y', false);
        screen.Advance(60_000);

        Assert.Equal(StartupMenuMode.Training, session.Mode);
        Assert.True(screen.CoversScreen);
        var known = mage.Spells.Known.ToArray();
        screen.PressKey((char)27, false);
        Assert.Equal(StartupMenuMode.Training, session.Mode);
        screen.PressKey(Up, true);
        screen.PressKey('L', false);

        Assert.Equal(StartupMenuMode.MainMenu, session.Mode);
        Assert.Single(Enumerable.Range(0, known.Length), index => mage.Spells.Known[index] != known[index]);
    }

    [Fact]
    public void BeginAdventuringTransitionsTheGameLoop()
    {
        var session = CreateSession();
        CreatePartyMember(session);

        Choose(session, "Begin Adventuring");

        Assert.Equal(GameLoopPhase.Exploration, session.GameLoop.Phase);
        Assert.Equal(StartupMenuMode.Adventure, session.Mode);
    }

    [Fact]
    public void DestroyedPartyReturnsToEmptyMenuAndCanLoadOrCreate()
    {
        // EclVm.GameLoop, eclvm.pas:2144-2152; fixmain.pas:131-135;
        // GameInit.ResetGameState, gameinit.pas:240-246, 266-274.
        var saved = new CampSession(new Party([CreateCharacter(2, "Saved")]));
        saved.Party.Select(new CharacterId(2));
        var session = CreateSession(
            discoverPartySaves: () => ['A'],
            loadParty: _ => saved);
        session.Party.Add(CreateCharacter(1, "Fallen"));
        var oldParty = session.Party;
        var oldCamp = session.Camp;
        oldCamp.RestoreWorldState(new KrynnWorldState());
        Choose(session, "Begin Adventuring");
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
        Choose(session, "Create New Character");
        CancelCreation(session);
        Choose(session, "Load Saved Game");
        Press(Menu(session), "A");
        Menu(session).Advance(0);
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
        Choose(session, "Create New Character");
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

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<
        PartyScreenSession, System.Runtime.CompilerServices.StrongBox<int>> Cursors = [];

    // The party menu, open on a canvas as the host opens it.
    private static PartyScreenSession Menu(StartupMenuSession session) => OpenPartyScreen(session, StartupMenuMode.MainMenu);

    // Moves the party menu's cursor to the entry and chooses it.
    private static void Choose(StartupMenuSession session, string caption)
    {
        List<string> entries = session.Party.Members.Count == 0
            ? ["Create New Character", "Add Character to Party", "Load Saved Game", "Initialize Mouse/Joystick", "Exit to DOS"]
            :
            [
                "Create New Character", "Drop Character", "Modify Character",
                .. session.GameLoop.TrainingMask > 0 ? new[] { "Train Character", "Knight Change Order" } : [],
                "View Character", "Add Character to Party", "Remove Character from Party", "Save Current Game", "Begin Adventuring",
                "Exit to DOS",
            ];
        var menu = Menu(session);
        // Some tests change the party behind the menu; Escape and No draw it again.
        menu.PressKey((char)27, false);
        Press(menu, "N");
        var cursor = Cursors.GetOrCreateValue(menu);
        var from = Math.Min(cursor.Value, entries.Count - 1);
        var to = entries.IndexOf(caption);
        Assert.True(to >= 0, caption);
        for (var row = from; row != to; row += Math.Sign(to - row))
        {
            menu.PressKey(to > row ? Down : Up, true);
        }
        cursor.Value = to;
        menu.PressKey('\r', false);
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
