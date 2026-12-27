using ModernGoldBox.Core.Camp;
using ModernGoldBox.Presentation;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core;
using System.Buffers.Binary;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CampScreenSessionTests
{
    [Fact]
    public void DisplayUsesSourceVisibilityAndFunkyFallback()
    {
        var character = CreateCharacter(1, "Effects");
        character.AddEffect(new(new(EffectKind.StinkingCough), 1, 0, 0));
        character.AddEffect(new(new(EffectKind.AnimateDeadTransformation), 1, 0, 0));
        var screen = new CampScreenSession(
            new CampSession(new Party([character])),
            new FixedRandom());

        Assert.DoesNotContain(screen.DisplayRows, row => row.Text.Contains("Stinking Cloud"));
        Assert.Contains((" Funky--32", false), screen.DisplayRows);
    }

    // camp.pas:607-704: Display is the Magic menu's fourth word, and leaving the list goes back to it.
    [Fact]
    public void LeavingDisplayGoesBackToTheMagicMenu()
    {
        var screen = new CampScreenSession(
            new CampSession(new Party([CreateCharacter(1, "First")])),
            new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(3);
        screen.Activate();
        Assert.Equal(CampScreenMode.Display, screen.Mode);
        Assert.Equal(
            [(" ", true), ("First", true), (" <No Spell Effects>", false), (" ", true)],
            screen.DisplayRows);

        screen.LeaveDisplay();

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(3, screen.Selection);
    }

    [Fact]
    public void ViewUsesSelectableCharacterViewSession()
    {
        var character = CreateCharacter(1, "Viewer");
        character.Money = character.Money.With(CoinType.Steel, 10);
        var screen = new CampScreenSession(
            new CampSession(new Party([character])),
            new FixedRandom());

        screen.MoveSelection(1);
        screen.Activate();

        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Equal(
            ["Trade", "Drop", "Exit"],
            view.Options);
        screen.MoveViewActionSelection(1);
        screen.Activate();
        Assert.Equal(CharacterViewMode.MoneyTypes, view.Mode);

        screen.Cancel();
        screen.Cancel();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void ExtendedKeysSelectCampViewCharacter()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var screen = new CampScreenSession(
            new CampSession(new Party([first, second])),
            new FixedRandom());

        screen.SelectNext();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Same(
            second,
            Assert.IsType<CharacterViewSession>(
                screen.CharacterView).Character);
    }

    [Fact]
    public void PicsIsShownButDoesNothing()
    {
        // gdconsts.pas:152 lists Pics in the Alter menu; camp.pas:941-957
        // would open the Pics/Animation toggles. PORT DEFECT on the user's
        // instruction: pictures always display, so Pics does nothing.
        var camp = new CampSession(
            new Party([CreateCharacter(1, "First")]));
        var screen = new CampScreenSession(camp, new FixedRandom());
        Assert.True(screen.ActivateHotkey('A'));

        Assert.True(screen.ActivateHotkey('P'));

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(
            ["Order", "Drop", "Speed", "Icon", "Pics", "Level", "Exit"],
            screen.Options);
        Assert.True(camp.Options.PicturesEnabled);
        Assert.True(camp.Options.AnimationsEnabled);

        screen.MoveSelection(4 - screen.Selection);
        screen.Activate();

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.True(camp.Options.PicturesEnabled);
    }

    [Fact]
    public void SourceMenusUseExpectedOrderAndHotkeys()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "First")])),
            new FixedRandom());

        Assert.Equal(
            ["Save", "View", "Magic", "Rest", "Alter", "Fix", "Exit"],
            screen.Options);
        Assert.True(screen.ActivateHotkey('M'));
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(
            ["Cast", "Memorize", "Scribe", "Display", "Rest", "Exit"],
            screen.Options);

        screen.Cancel();
        Assert.True(screen.ActivateHotkey('A'));
        Assert.Equal(
            ["Order", "Drop", "Speed", "Icon", "Pics", "Level", "Exit"],
            screen.Options);
        Assert.True(screen.ActivateHotkey('L'));
        Assert.Equal(
            ["Novice", "Squire", "Veteran", "Adept", "Champion"],
            screen.Options);
    }

    [Fact]
    public void PositionAndTimeUsesSourceFacingAndCampingSuffix()
    {
        // charhlp.pas:1562-1596: 3D areas double the facing offset,
        // format HH:MM, and append " camping" in the camp interface.
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1CC),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x3FE),
            1);
        var camp = new CampSession(
            new Party([CreateCharacter(1, "First")]));
        camp.RestoreWorldState(new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            2,
            0,
            0,
            0,
            2,
            [-1, -1, -1],
            [-1, -1, -1]));
        camp.RestoreModernState(
            [0, 4, 3, 5, 0, 0, 0],
            0,
            0);

        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        Assert.Equal(
            "7,13 S 05:34 camping",
            screen.PositionAndTime);
    }

    [Fact]
    public void PositionAndTimeOmitsCoordinatesWhenAreaIsLocked()
    {
        var zone0 = new byte[KrynnWorldState.Zone0Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1F6),
            1);
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x3FE),
            2);
        var camp = new CampSession(
            new Party([CreateCharacter(1, "First")]));
        camp.RestoreWorldState(new KrynnWorldState(
            zone0,
            new byte[KrynnWorldState.Zone1Length],
            new byte[KrynnWorldState.Zone2Length],
            1,
            7,
            13,
            1,
            0,
            0,
            0,
            2,
            [-1, -1, -1],
            [-1, -1, -1]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        Assert.Equal("SE 00:00 camping", screen.PositionAndTime);
    }

    [Fact]
    public void IconUsesCurrentCharacterAppearanceEditorAndReturnsToAlter()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var screen = new CampScreenSession(
            new CampSession(new Party([first, second])),
            new FixedRandom());
        screen.SelectNext();
        screen.ActivateHotkey('A');
        screen.ActivateHotkey('I');

        Assert.Equal(CampScreenMode.Icon, screen.Mode);
        Assert.Same(second, screen.IconTarget);

        screen.CompleteIcon(new IconLook(4, 7, 2, [1, 2, 3, 4, 5, 6]));

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(3, screen.Selection);
        Assert.Null(screen.IconTarget);
        Assert.Equal("Icon updated.", screen.Status);
        Assert.Equal(7, second.Appearance.IconBody);
        Assert.Equal(5, second.Appearance.IconColors[4]);
    }

    [Fact]
    public void DifficultyLoadsFromAndWritesBackToWorldState()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "First")]));
        var world = camp.GetOrCreateKrynnWorld();
        world.SetDifficulty(4);
        camp.RestoreWorldState(world);
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());
        Assert.Equal(Difficulty.Adventurer, camp.Options.Difficulty);

        screen.ActivateHotkey('A');
        screen.ActivateHotkey('L');
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(Difficulty.Champion, camp.Options.Difficulty);
        Assert.Equal(5, world.Difficulty);
    }

    [Fact]
    public void SpeedMenuUsesSourceArrowsAndPersistsSavedWorldSpeed()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var camp = new CampSession(new Party([first, second]));
        var world = camp.GetOrCreateKrynnWorld();
        world.SetGameDelay(2);
        camp.RestoreWorldState(world);
        camp.Party.SelectNext();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());
        screen.ActivateHotkey('A');
        screen.ActivateHotkey('S');

        Assert.Equal(CampScreenMode.Speed, screen.Mode);
        Assert.Equal(
            "Game Speed = 2 (0=fastest 9=slowest)",
            screen.Status);
        Assert.Same(second, camp.Party.Current);

        screen.SelectPrevious();
        Assert.Equal(3, camp.Options.GameDelay);
        Assert.Equal(3, world.GameDelay);
        Assert.Same(second, camp.Party.Current);

        screen.SelectNext();
        Assert.Equal(2, camp.Options.GameDelay);
        Assert.Equal(2, world.GameDelay);
        Assert.Same(second, camp.Party.Current);

        for (var count = 0; count < 4; count++)
        {
            screen.SelectNext();
        }
        Assert.Equal(0, camp.Options.GameDelay);
        Assert.DoesNotContain("Faster", screen.Options);
        Assert.Contains("Slower", screen.Options);

        for (var count = 0; count < 10; count++)
        {
            screen.SelectPrevious();
        }
        Assert.Equal(9, camp.Options.GameDelay);
        Assert.DoesNotContain("Slower", screen.Options);
        Assert.Contains("Faster", screen.Options);
        Assert.Equal(9, world.GameDelay);
    }

    [Fact]
    public void PartyOrderExitReturnsToAlterFromSelectAndPlaceModes()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([
                    CreateCharacter(1, "First"),
                    CreateCharacter(2, "Second"),
                ])),
            new FixedRandom());
        screen.ActivateHotkey('A');
        screen.ActivateHotkey('O');
        Assert.Equal(CampScreenMode.PartyOrder, screen.Mode);

        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(0, screen.Selection);

        screen.ActivateHotkey('O');
        screen.Activate();
        Assert.True(screen.PlacingPartyMember);
        screen.ActivateHotkey('E');

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(0, screen.Selection);
        Assert.False(screen.PlacingPartyMember);
    }

    [Fact]
    public void DropMenuConfirmsBeforeRemovingCurrentCharacter()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var camp = new CampSession(new Party([first, second]));
        var screen = new CampScreenSession(camp, new FixedRandom());
        screen.ActivateHotkey('A');
        screen.ActivateHotkey('D');

        Assert.Equal(CampScreenMode.DropConfirm, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.Equal("First will be gone", screen.Status);
        screen.MoveSelection(-1);
        Assert.Equal(2, camp.Party.Members.Count);
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(2, camp.Party.Members.Count);
        Assert.Equal("Breathes a sigh of relief", screen.Status);

        screen.ActivateHotkey('D');
        screen.ActivateHotkey('Y');

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Single(camp.Party.Members);
        Assert.Same(second, camp.Party.Current);
        Assert.Equal("First bids you farewell", screen.Status);
    }

    [Fact]
    public void DroppingLastMemberUsesQuitConfirmation()
    {
        var character = CreateCharacter(1, "Only");
        var camp = new CampSession(new Party([character]));
        var screen = new CampScreenSession(camp, new FixedRandom());
        screen.ActivateHotkey('A');
        screen.ActivateHotkey('D');

        Assert.Equal(CampScreenMode.QuitConfirm, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.Equal("Quit to DOS?", screen.Status);
        screen.ActivateHotkey('N');
        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.True(camp.IsActive);

        screen.ActivateHotkey('D');
        screen.ActivateHotkey('Y');
        Assert.True(screen.QuitRequested);
        Assert.False(camp.IsActive);
        Assert.Same(character, camp.Party.Current);
    }

    [Fact]
    public void ViewExitHotkeyReturnsToTheCampMenu()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: MenuHorizontal
        // returns the hotkey at once and the loop ends on 'E'.
        var camp = new CampSession(
            new Party([CreateCharacter(1, "First")]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.View, screen.Mode);

        screen.Type('e');

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.Null(screen.CharacterView);
    }

    [Fact]
    public void RestAndViewUseActiveCampState()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var camp = new CampSession(new Party([first, second]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(3);
        screen.Activate();
        var rest = ChampionsRestScreenTests.Start(screen);
        rest.Press('R');
        rest.Wait();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(0, screen.Selection);

        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(
            first,
            Assert.IsType<CharacterViewSession>(
                screen.CharacterView).Character);
    }

    [Fact]
    public void ViewItemsUseItemLineMarksMagicItemsUnderDetectMagic()
    {
        // charhlp.pas:477-487 PrintItemString: "* " precedes a magical
        // item (plus, save bonus or cursed) while anyone in the party
        // has Detect Magic (effect 5).
        var fighter = CreateCharacter(1, "Fighter");
        var other = CreateCharacter(2, "Other");
        other.AddEffect(new(KnownEffectIds.DetectMagic, 1, 0, 0));
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 1, 0))
        {
            Equipped = true,
            Plus = 1,
        };
        fighter.AddItem(wand);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter, other])),
            new FixedRandom(),
            baseItems: CreateItemCatalog(50));
        screen.MoveSelection(1);
        screen.Activate();
        screen.Type('I');
        screen.Type('U');

        Assert.Equal(
            "* Wand",
            Assert.Single(screen.CastMessages).Item);
    }

    [Fact]
    public void AlterAndExitUpdatePartyAndSession()
    {
        var camp = new CampSession(
            new Party([
                CreateCharacter(1, "First"),
                CreateCharacter(2, "Second"),
            ]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(4);
        screen.Activate();
        screen.Activate();
        screen.SelectNext();
        screen.Activate();
        screen.SelectPrevious();

        Assert.Same(
            "Second",
            camp.Party.Members[0].Identity.Name);

        screen.Cancel();
        screen.Cancel();
        screen.MoveSelection(2);
        screen.Activate();

        Assert.True(screen.ExitRequested);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void CastIsRefusedInAnAntiMagicAreaButMemorizeIsNot()
    {
        // camp.pas:CanDoSpellActivity, lines 263-264: a nonzero ANTI_MAGIC
        // word ($4BE5) refuses only activity 1 (cast); memorize and scribe
        // still pass.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var camp = new CampSession(new Party([cleric]));
        var world = camp.GetOrCreateKrynnWorld();
        BinaryPrimitives.WriteUInt16LittleEndian(
            world.Zone0Storage.Span.Slice(0x1CA, sizeof(ushort)),
            1);
        camp.RestoreWorldState(world);

        var cast = new CampScreenSession(camp, new FixedRandom());
        cast.MoveSelection(2);
        cast.Activate();
        cast.Activate();

        // camp.pas:277 PrintCreatureMessage says why, and no list shows.
        Assert.Equal("cannot cast spells in this area", cast.CastScreenHost.Refusal());
        var refused = ChampionsCastScreenTests.Start(cast);
        Assert.False(refused.Screen.ListShown);
        refused.Wait();
        Assert.Equal(CampScreenMode.Magic, cast.Mode);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), cleric.Spells.Memorized[0]?.Spell);

        var memorize = new CampScreenSession(camp, new FixedRandom());
        memorize.MoveSelection(2);
        memorize.Activate();
        memorize.MoveSelection(1);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
    }

    private static (Character Caster, Character Target, CampSession Camp)
        CreateMapCastParty()
    {
        var caster = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        caster.Progression.SetClassLevel(0, 1);
        caster.Abilities[Ability.Wisdom] = new(10, 10);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2, "Target");
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        return (
            caster,
            target,
            new CampSession(new Party([caster, target])));
    }

    [Fact]
    public void LeavingCampLeavesTheMenuHighlightForTheMap()
    {
        // camp.pas:1158-1160: the loop ends on 'E' or Escape from the camp
        // menu, whose highlight (the shared horizontalChoice) the map menu
        // starts on next (eclvm.pas:2123). E selects Exit, option 7.
        var (_, _, camp) = CreateMapCastParty();
        var exit = new CampScreenSession(camp, new FixedRandom());

        Assert.True(exit.ActivateHotkey('E'));

        Assert.True(exit.ExitRequested);
        Assert.Equal(CampScreenMode.Commands, exit.Mode);
        Assert.Equal(6, exit.Selection);

        // Escape leaves the highlight where it was.
        var escape = new CampScreenSession(camp, new FixedRandom());
        escape.MoveSelection(2);
        escape.Cancel();

        Assert.True(escape.ExitRequested);
        Assert.Equal(CampScreenMode.Commands, escape.Mode);
        Assert.Equal(2, escape.Selection);
    }

    [Fact]
    public void MapViewOpensTheCurrentCharacterWithoutEnteringCamp()
    {
        // explore.pas, lines 350-353 call ViewChar.ViewCharMenu from the
        // map: no PrimeCamp. VIEW_3D offers Use like CAMPING
        // (viewchar.pas:485-489).
        var fighter = CreateCharacter(1, "Fighter");
        fighter.AddItem(new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 11, 0))
        {
            Equipped = true,
        });
        var other = CreateCharacter(2, "Other");
        var camp = new CampSession(new Party([fighter, other]));

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.View);

        Assert.False(camp.IsActive);
        Assert.False(screen.ExitRequested);
        Assert.Equal(CampScreenMode.View, screen.Mode);
        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Same(fighter, view.Character);
        screen.Type('I');
        Assert.Contains("Use", view.ItemActionOptions);
        Assert.False(screen.MapCommandEnded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapViewExitOrEscapeReturnsToTheMapWithARedraw(bool escape)
    {
        // viewchar.pas:339-383: E or Escape (#0) ends the loop and
        // DisplayNoncombatInterface always runs; nothing is printed.
        var (_, _, camp) = CreateMapCastParty();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.View);

        if (escape)
        {
            screen.Cancel();
        }
        else
        {
            screen.Type('E');
        }

        Assert.True(screen.MapCommandEnded);
        Assert.True(screen.MapCommandRedraw);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void SaveChoosesSlotAndOverwritesDirectly()
    {
        char? savedSlot = null;
        var overwriteRequested = false;
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
            {
                savedSlot = slot;
                overwriteRequested = overwrite;
                return $"SAVGAM{slot}.COK";
            }));

        screen.Activate();
        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        // saveload.pas:791-792: the notice is up before the files are
        // written.
        Assert.Equal(PleaseWaitStep.SavingText, screen.PleaseWait.Text);
        Assert.Null(savedSlot);
        Assert.False(screen.Session.RecentlySaved);
        Assert.True(screen.RunPendingWork());
        // saveload.pas:SaveGame, line 829: recentlySaved once written.
        Assert.True(screen.Session.RecentlySaved);
        Assert.Null(screen.PleaseWait.Text);
        Assert.Equal('B', savedSlot);
        Assert.True(overwriteRequested);
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        screen.Activate();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        // YesNoMenu leaves horizontalChoice on No, option 2
        // (menucore.pas:747), so camp.pas:1153 highlights View.
        Assert.Equal(1, screen.Selection);
    }

    [Fact]
    public void EscapeFromSaveSlotsStillAsksQuitToDos()
    {
        var saved = false;
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, slot, _) =>
            {
                saved = true;
                return $"SAVGAM{slot}.DAT";
            }));

        screen.Activate();
        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.Cancel();

        // saveload.pas:765 leaves SaveGame on Escape; camp.pas:1169
        // asks the question anyway, No highlighted (menucore.pas:747).
        Assert.False(saved);
        Assert.False(screen.Session.RecentlySaved);
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.Null(screen.SaveMessage);
    }

    [Fact]
    public void EscapeDoesNotLeaveQuitToDos()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, slot, _) => $"SAVGAM{slot}.DAT"));

        screen.Activate();
        screen.Activate();
        screen.RunPendingWork();
        screen.Cancel();

        // menucore.pas:748-750: YesNoMenu repeats until Y or N.
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        Assert.False(screen.QuitRequested);
        Assert.True(screen.ActivateHotkey('N'));
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.False(screen.QuitRequested);
    }

    [Fact]
    public void FailedSaveShowsMessageThenAsksQuitToDos()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, _, _) =>
                throw new IOException("disk full")));

        screen.Activate();
        screen.Activate();
        screen.RunPendingWork();

        // saveload.pas:773-788: DisplayAndPause, then SaveGame exits and
        // camp.pas:1169 asks Quit TO DOS.
        Assert.False(screen.Session.RecentlySaved);
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        Assert.Equal("Save failed: disk full", screen.SaveMessage);
        // Any key ends the pause and does nothing else
        // (textrend.pas:472).
        Assert.True(screen.ActivateHotkey('Y'));
        Assert.Null(screen.SaveMessage);
        Assert.False(screen.QuitRequested);
        Assert.Equal(1, screen.Selection);
        screen.MoveSelection(-1);
        screen.Activate();
        Assert.True(screen.QuitRequested);
    }

    [Fact]
    public void CampPictureAnimatesOnlyInAnimatingMenus()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, slot, _) => $"SAVGAM{slot}.DAT"));
        // Durations in tenths of a second: 10 waits 100 hundredths.
        screen.SetPicture([10, 20]);

        // The first pass of the camp menu (camp.pas:1153) starts the
        // frame timer (menucore.pas:215).
        Assert.True(screen.PictureAnimates);
        screen.AdvancePicture(1000);
        screen.AdvancePicture(1099);
        Assert.Equal(0, screen.PictureFrame);
        screen.AdvancePicture(1100);
        Assert.Equal(1, screen.PictureFrame);

        // SaveGame's slot menu animates while camping
        // (saveload.pas:762-763); choosing Save restarts the timer.
        screen.Activate();
        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.AdvancePicture(5000);
        screen.AdvancePicture(5199);
        Assert.Equal(1, screen.PictureFrame);
        screen.AdvancePicture(5200);
        Assert.Equal(0, screen.PictureFrame);

        // YesNoMenu does not animate (menucore.pas:749): the frame stays.
        screen.Activate();
        screen.RunPendingWork();
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        Assert.False(screen.PictureAnimates);
        screen.AdvancePicture(9000);
        Assert.Equal(0, screen.PictureFrame);

        // Back on the camp menu the timer starts again from its first
        // pass, not from the last frame change.
        screen.ActivateHotkey('N');
        screen.AdvancePicture(20000);
        Assert.Equal(0, screen.PictureFrame);
        screen.AdvancePicture(20100);
        Assert.Equal(1, screen.PictureFrame);
    }

    [Fact]
    public void PrevNextCharacterRestartsThePictureTimer()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party(
                [
                    CreateCharacter(1, "First"),
                    CreateCharacter(2, "Second"),
                ])),
            new FixedRandom());
        screen.SetPicture([10, 10]);

        screen.AdvancePicture(0);
        screen.AdvancePicture(90);
        // An extended key ends MenuHorizontal (menucore.pas:265) and
        // camp.pas:1153 calls it again.
        screen.SelectNext();
        screen.AdvancePicture(95);
        screen.AdvancePicture(150);
        Assert.Equal(0, screen.PictureFrame);
        screen.AdvancePicture(195);
        Assert.Equal(1, screen.PictureFrame);

        // Left and right stay inside the call (menucore.pas:253-264).
        screen.MoveSelection(1);
        screen.AdvancePicture(295);
        Assert.Equal(0, screen.PictureFrame);
    }

    [Fact]
    public void QuitAfterSaveRequestsApplicationExit()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, slot, _) =>
                $"SAVGAM{slot}.DAT"));

        screen.Activate();
        screen.Activate();
        screen.RunPendingWork();
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        screen.MoveSelection(-1);
        screen.Activate();

        Assert.True(screen.QuitRequested);
        Assert.True(screen.ExitRequested);
    }

    [Fact]
    public void TenthSaveUsesInteractiveCompatibilityChallenge()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var saved = false;
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
            {
                saved = true;
                return $"SAVGAM{slot}.COK";
            }));

        screen.Activate();
        Assert.Equal(
            CampScreenMode.CopyProtection,
            screen.Mode);
        // camp.pas:1161-1163: the tenth save asks RuleBookCheck's
        // question; FixedRandom makes camp.pas:144 pick question 1.
        var question = Assert.IsType<RuleBookQuestion>(
            screen.CopyProtectionQuestion);
        Assert.Equal("INTRODUCTION", question.Heading);
        foreach (var character in question.Answer)
        {
            screen.Type(character);
        }
        screen.Activate();

        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.Activate();
        screen.RunPendingWork();
        Assert.True(saved);
        Assert.Equal(0, camp.SaveCountSinceChallenge);
    }

    [Fact]
    public void DeveloperSkipOpensSaveSlotsOnTheTenthSave()
    {
        // User override of camp.pas:1161-1166 for developer mode.
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
                $"SAVGAM{slot}.COK"),
            skipSaveRuleBookCheck: true);
        screen.Activate();

        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
    }

    [Fact]
    public void RuleBookCheckKeepsItsQuestionAndAcceptsLowercase()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
                $"SAVGAM{slot}.COK"));
        screen.Activate();
        var first = Assert.IsType<RuleBookQuestion>(
            screen.CopyProtectionQuestion);

        // camp.pas:144 picks the question once; a wrong reply asks it
        // again (camp.pas:142-165).
        screen.Type('X');
        screen.Activate();
        Assert.Equal(CampScreenMode.CopyProtection, screen.Mode);
        Assert.Same(first, screen.CopyProtectionQuestion);
        Assert.Equal(string.Empty, screen.TextInput);

        // textrend.pas:425: keys past 'z' are ignored;
        // textrend.pas:444-445 upper-cases the reply.
        screen.Type('{');
        foreach (var character in first.Answer.ToLowerInvariant())
        {
            screen.Type(character);
        }
        Assert.Equal(first.Answer.ToLowerInvariant(), screen.TextInput);
        screen.Activate();

        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
    }

    [Fact]
    public void ThreeWrongRuleBookRepliesEndTheGameWithoutSaving()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var saved = false;
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
            {
                saved = true;
                return $"SAVGAM{slot}.COK";
            }));
        screen.Activate();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(CampScreenMode.CopyProtection, screen.Mode);
            screen.Type('X');
            screen.Activate();
        }

        // camp.pas:1163-1164: RuleBookCheck = 0 runs GameIo.ExitGame,
        // which halts (gameio.pas:76) before SaveGame (line 1167).
        Assert.True(screen.QuitRequested);
        Assert.False(camp.IsActive);
        Assert.False(saved);
    }

    [Fact]
    public void CanceledCompatibilityChallengeCanBeRestarted()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
                $"SAVGAM{slot}.COK"));
        screen.Activate();
        screen.Cancel();
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        screen.Activate();

        Assert.Equal(
            CampScreenMode.CopyProtection,
            screen.Mode);
    }

    [Fact]
    public void MessagePauseFollowsTheGameSpeed()
    {
        // textrend.pas:514-517: PauseOnly waits gameDelay * 100 ms;
        // gameinit.pas:158 starts the game at speed 4.
        var (screen, camp, _) = CreateRestScreen();

        Assert.Equal(0.4, screen.MessagePauseSeconds, 6);
        camp.Options.SlowDown();
        Assert.Equal(0.5, screen.MessagePauseSeconds, 6);
    }

    private static (
        CampScreenSession Screen,
        CampSession Camp,
        Character Cleric) CreateRestScreen()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        var camp = new CampSession(new Party([cleric]));
        return (new(camp, new FixedRandom()), camp, cleric);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CharacterClass characterClass =
            CharacterClass.Fighter) =>
        new(
            new(
                new(id),
                name,
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());

    private static BaseItemCatalog CreateItemCatalog(
        params byte[] types) =>
        new(types.Select(type => KeyValuePair.Create(
            new ItemTypeId(type),
            new BaseItemDefinition(
                Slot: 12,
                Hands: 0,
                LargeDamageRolls: 0,
                LargeDamageDice: 0,
                LargeDamageModifier: 0,
                RateOfFire: 0,
                ArmorDescription: 0,
                DefenseFlags: 0,
                WeaponFlag: 0,
                SmallDamageRolls: 0,
                SmallDamageDice: 0,
                SmallDamageModifier: 0,
                Range: 0,
                ClassMask: 0,
                Properties: 0))));

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
