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

        Assert.DoesNotContain(
            screen.DisplayLines,
            line => line.Contains("Stinking Cloud"));
        Assert.Contains(" Funky--32", screen.DisplayLines);
    }

    [Fact]
    public void DisplayUsesPagedWindowSelection()
    {
        var members = Enumerable.Range(1, 6)
            .Select(index => CreateCharacter(
                index,
                $"Effects {index}"))
            .ToArray();
        members[0].AddEffect(new(new(EffectKind.Bless), 1, 0, 0));
        members[0].AddEffect(new(new(EffectKind.Curse), 1, 0, 0));
        var screen = new CampScreenSession(
            new CampSession(new Party(members)),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(3);
        screen.Activate();

        Assert.Equal(CampScreenMode.Display, screen.Mode);
        Assert.Equal(19, screen.DisplayPageLines.Count);
        Assert.Contains("Next", screen.DisplayActions);
        // Row 0 is blank and row 1 a name; neither takes the highlight.
        Assert.Equal(2, screen.DisplaySelectionRow);
        screen.MoveSelection(-1);
        Assert.NotEqual(0, screen.DisplaySelectionRow);
        screen.MoveSelection(1);
        Assert.Equal(2, screen.DisplaySelectionRow);
        Assert.False(screen.IsDisplayHeading(
            screen.DisplaySelectionRow));

        screen.Activate();

        Assert.Equal(CampScreenMode.Display, screen.Mode);
        Assert.Contains("Prev", screen.DisplayActions);
        Assert.DoesNotContain("Next", screen.DisplayActions);

        screen.ActivateHotkey('E');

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
        Assert.Same(second, screen.Appearance!.Character);
        Assert.Equal(
            ["Parts", "1st-color", "2nd-color", "Size", "Exit"],
            screen.Appearance.Options);

        screen.ActivateHotkey('P');
        Assert.Equal(
            CharacterAppearanceMode.Parts,
            screen.Appearance.Mode);
        screen.Cancel();
        Assert.Equal(
            CharacterAppearanceMode.Main,
            screen.Appearance.Mode);

        screen.ActivateHotkey('E');
        Assert.Equal(
            CharacterAppearanceMode.Confirmation,
            screen.Appearance.Mode);
        screen.ActivateHotkey('Y');

        Assert.Equal(CampScreenMode.Alter, screen.Mode);
        Assert.Equal(3, screen.Selection);
        Assert.Null(screen.Appearance);
        Assert.Equal("Icon updated.", screen.Status);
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
        screen.Type('R');
        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
        }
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
    public void ViewItemsUseCastsThroughCampAndReturnsToTheItemMenu()
    {
        // CAMPING offers Use (viewchar.pas:485-489). UseItem casts a
        // non-scroll item's spell (effect and $7F, lines 770-772) and,
        // outside combat, leaves done False, so the item menu returns
        // (lines 523-526). It first prints "uses an item" with the item
        // (lines 782-791). Without an item catalog the camp cast refuses
        // the item, and that modern message is shown on the item menu.
        var fighter = CreateCharacter(1, "Fighter");
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 11, 0))
        {
            Equipped = true,
        };
        fighter.AddItem(wand);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter])),
            new FixedRandom());
        screen.MoveSelection(1);
        screen.Activate();
        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Contains("Use", view.ItemActionOptions);

        screen.Type('I');
        screen.Type('U');

        var usesAnItem = Assert.Single(screen.CastMessages);
        Assert.Equal("uses an item", usesAnItem.Detail);
        screen.AdvanceCastMessage();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Null(view.ItemUseRequest);
        Assert.Contains("item catalog", view.Status);
        Assert.Contains(wand, fighter.Inventory);
    }

    [Fact]
    public void ViewItemsUseOfAScrollListsItsSpellsAndCancelReturnsToItems()
    {
        // UseItem shows the scroll's spells (SpellMenu 2, line 768); an
        // abandoned cast leaves done False and the item menu returns.
        var mage = CreateCharacter(1, "Mage", CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.DetectMagicMage), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        });
        var screen = new CampScreenSession(
            new CampSession(new Party([mage])),
            new FixedRandom());
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');

        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.Null(screen.CharacterView);
        Assert.Single(screen.Options);
        // viewchar.pas:771 UseItem's SpellMenu(2, 1): "on Scroll".
        Assert.Equal("Spells on Scroll", screen.SpellMenuTitle);
        Assert.True(screen.SpellMenuUsesTitleInset);

        screen.Cancel();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        // magic.pas:974-975 and viewchar.pas:774-775 print nothing.
        Assert.Equal(string.Empty, view.Status);
    }

    [Fact]
    public void ViewItemsUseOfACureLightWoundsScrollPicksTargetFromRoster()
    {
        // viewchar.pas:768 SpellMenu(2) lists the scroll; CastSpell
        // reaches magic.pas:888-890 NoncombatCastTargetMenu for a
        // targeting-2 spell (Cure Light Wounds, 3):
        // DisplayNoncombatInterface then SelectChar('Cast Spell on
        // whom', True, True, lastTarget), which starts on the caster
        // (magic.pas:878) and offers 'Select Exit' (charhlp.pas:1694-1705).
        var (screen, cleric, target, _) = CreateClericScrollUse();
        screen.Activate();

        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        Assert.Null(screen.SpellMenuTitle);
        Assert.Null(screen.ItemUseSheet);
        Assert.Equal(string.Empty, screen.Status);
        Assert.Equal(
            "Cast Spell on whom ",
            CampScreenSession.CastTargetQuery);
        Assert.Equal(
            ["Select", "Exit"],
            CampScreenSession.CastTargetActions);
        Assert.Equal(0, screen.CastTargetActionSelection);
        Assert.Same(cleric, screen.CastTargetHighlight);
        Assert.Same(cleric, screen.Session.Party.Current);

        // charhlp.pas:1708-1712: Down moves the cursor, wrapping to the
        // head; the caster stays the current character.
        screen.MoveSelection(1);
        Assert.Same(target, screen.CastTargetHighlight);
        Assert.Same(cleric, screen.Session.Party.Current);
        screen.MoveSelection(1);
        Assert.Same(cleric, screen.CastTargetHighlight);
        screen.MoveSelection(-1);
        Assert.Same(target, screen.CastTargetHighlight);

        // Left/Right wrap over Select/Exit (menucore.pas:253-263).
        screen.MoveCastAction(1);
        Assert.Equal(1, screen.CastTargetActionSelection);
        screen.MoveCastAction(1);
        Assert.Equal(0, screen.CastTargetActionSelection);

        Assert.True(screen.ActivateHotkey('S'));

        Assert.True(target.CurrentHitPoints > 1);
        Assert.DoesNotContain(
            screen.CastMessages,
            message => message.Cast);
        Assert.Contains(
            screen.CastMessages,
            message => message.Character == "Target");
        Assert.False(HasCureLightWoundsScroll(cleric));
    }

    [Fact]
    public void ViewItemsUseScrollTargetExitReturnsToItemsWithoutCasting()
    {
        // charhlp.pas:1726-1728: 'E' (allowExit) or Escape (key 0,
        // menucore.pas:269-273) gives a nil selection; magic.pas:891-895
        // casts nothing, and UseItem leaves done False so the item menu
        // returns with no message (viewchar.pas:774-775).
        foreach (var exit in new Action<CampScreenSession>[]
                 {
                     screen => screen.ActivateHotkey('E'),
                     screen => screen.Cancel(),
                     screen =>
                     {
                         screen.MoveCastAction(1);
                         screen.Activate();
                     },
                 })
        {
            var (screen, cleric, target, view) = CreateClericScrollUse();
            screen.Activate();
            Assert.Equal(CampScreenMode.CastTarget, screen.Mode);

            exit(screen);

            Assert.Equal(CampScreenMode.View, screen.Mode);
            Assert.Same(view, screen.CharacterView);
            Assert.Equal(CharacterViewMode.Items, view.Mode);
            Assert.Equal(string.Empty, view.Status);
            Assert.Equal(1, target.CurrentHitPoints);
            Assert.True(HasCureLightWoundsScroll(cleric));
        }
    }

    [Fact]
    public void ViewItemsUseScrollShowsTheSharedSpellListAndTargetPicker()
    {
        // View > Items > Use on a scroll runs SpellMenu(2, 1) and the same target picker as the camp's Cast (viewchar.pas:771-775;
        // DECIDED 2026-12-24, CA-12): both are the shared menus, with Escape cancelling.
        var (screen, _, _, view) = CreateClericScrollUse();

        Assert.NotNull(screen.SharedSpells);
        screen.Activate();

        Assert.True(screen.SharedTarget);
        screen.ChooseCastTarget(false);

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
    }

    private static bool HasCureLightWoundsScroll(Character character) =>
        character.Inventory.Any(item =>
            item.Variant is ScrollData data &&
            new[] { data.First, data.Second, data.Third }.Any(
                spell => spell.Spell == new SpellId(SpellKind.CureLightWounds)));

    private static (
        CampScreenSession Screen,
        Character Cleric,
        Character Target,
        CharacterViewSession View) CreateClericScrollUse()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        var scroll = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        cleric.AddItem(scroll);
        var target = CreateCharacter(2, "Target");
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric, target])),
            new FixedRandom());
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        return (screen, cleric, target, view);
    }

    [Fact]
    public void ViewItemsUseOfAnEffectItemPrintsUsesAnItemAndNoStatus()
    {
        // viewchar.pas:782-791 UseItem: an item that is not a scroll
        // prints "<name> uses an item" and the item on row 22, then
        // pauses before CastSpell. magic.pas:943-944 prints no "casts"
        // line while usingItemFlag is set, and neither UseItem nor
        // UseItemMenu (lines 520-528) prints a bottom-line message once
        // the cast is done; the item spends a charge (lines 814-820).
        var fighter = CreateCharacter(1, "Fighter");
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 1, 0))
        {
            Equipped = true,
        };
        fighter.AddItem(wand);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter])),
            new FixedRandom(),
            baseItems: CreateItemCatalog(40, 50));
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        var message = Assert.Single(screen.CastMessages);
        Assert.False(message.Cast);
        Assert.Equal("Fighter", message.Character);
        Assert.Equal("uses an item", message.Detail);
        Assert.Equal("Wand", message.Item);

        screen.AdvanceCastMessage();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Equal(string.Empty, view.Status);
        Assert.DoesNotContain(screen.CastMessages, cast => cast.Cast);
        Assert.Equal(
            2,
            Assert.IsType<StandardItemData>(wand.Variant).Charges);
    }

    [Fact]
    public void ViewItemsUseOfACombatOnlyItemSpendsAChargeOnYes()
    {
        // magic.pas:922-928 CastSpell outside combat: a targeting-0 item
        // asks "Use it?"; Yes sets sel True without casting, so
        // viewchar.pas:814-820 UseItem still spends a charge. No message
        // follows. SOURCE DEFECT: the charge is lost with no effect.
        var fighter = CreateCharacter(1, "Fighter");
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 2, 0))
        {
            Equipped = true,
        };
        fighter.AddItem(wand);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter])),
            new FixedRandom(),
            baseItems: CreateItemCatalog(50));
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');
        screen.AdvanceCastMessage();
        Assert.Equal(CampScreenMode.CastCombatOnly, screen.Mode);
        // magic.pas:929-931: "That Item" / "is a combat-only item..."
        // over UseItem's item sheet, YesNoMenu('Use it? ') on No.
        Assert.Equal(
            ("That Item", "is a combat-only item...", "Use it? "),
            screen.CombatOnlyPrompt);
        Assert.Equal(1, screen.Selection);
        Assert.Same(view, screen.ItemUseSheet);
        Assert.Equal(string.Empty, screen.Status);
        // The question is the shared Yes/No over the sheet.
        Assert.Equal(("Use it? ", 1), screen.SharedQuestion);

        screen.ChooseYesNo(true);

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(string.Empty, view.Status);
        Assert.Empty(screen.CastMessages);
        Assert.Equal(
            2,
            Assert.IsType<StandardItemData>(wand.Variant).Charges);
    }

    [Fact]
    public void ViewItemsUseOfAScrollByANonCasterPrintsOopsBeforeTargeting()
    {
        // viewchar.pas:796-804: the class/thief check follows SpellMenu
        // and precedes CastSpell, so a targeting-2 spell (Cure Light
        // Wounds, 3) never reaches "Cast Spell on whom".
        var fighter = CreateCharacter(1, "Fighter");
        var scroll = new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        fighter.AddItem(scroll);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter])),
            new FixedRandom(),
            baseItems: CreateItemCatalog(40));
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');

        screen.Activate();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(
            "oops!",
            Assert.Single(screen.CastMessages).Detail);
        Assert.Contains(scroll, fighter.Inventory);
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
    public void ViewItemsUseOfAScrollByANonCasterPrintsOops()
    {
        // viewchar.pas:796-804 UseItem: a reader with no mage or cleric
        // class and thief level 9 or less prints "<name> oops!", casts
        // nothing and keeps the scroll (done stays False).
        var fighter = CreateCharacter(1, "Fighter");
        var scroll = new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.BlessCleric), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        fighter.AddItem(scroll);
        var screen = new CampScreenSession(
            new CampSession(new Party([fighter])),
            new FixedRandom(),
            baseItems: CreateItemCatalog(40, 50));
        screen.MoveSelection(1);
        screen.Activate();
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);

        screen.Activate();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(string.Empty, view.Status);
        var message = Assert.Single(screen.CastMessages);
        Assert.False(message.Cast);
        Assert.Equal("Fighter", message.Character);
        Assert.Equal("oops!", message.Detail);
        Assert.Null(message.Item);
        Assert.Contains(scroll, fighter.Inventory);
        Assert.Equal(
            new SpellId(SpellKind.BlessCleric),
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell);
    }

    [Fact]
    public void FixRunsSilentRestBeforeHealingAndRestoresRestTime()
    {
        // camp.pas:1118-1126: save the rest clock, run CampRest(False),
        // then heal and restore it. gametime.pas:529-537 always steps
        // five minutes, even when the calculated Fix time is shorter.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 9;
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        camp.RestTime.SetHoursAndMinutes(15);

        Assert.True(screen.ActivateHotkey('F'));

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.Null(screen.RestTimeDisplay);
        Assert.Equal(9, cleric.CurrentHitPoints);
        Assert.False(screen.RestMenuVisible);
        screen.Type('x');
        screen.TickRest();
        Assert.Equal(5, camp.Clock[GameClockUnit.Minute]);
        Assert.Equal(9, cleric.CurrentHitPoints);

        // The healing rest, then the second rest the cures take (CampFixRules).
        for (var i = 0; i < 200 && screen.Mode == CampScreenMode.Resting; i++)
        {
            screen.TickRest();
        }

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(10, cleric.CurrentHitPoints);
        Assert.Equal(15, camp.RestTime.Minutes);
    }

    [Fact]
    public void InterruptedFixDoesNotHealOrRestoreRestTime()
    {
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 9;
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        camp.RestTime.SetHoursAndMinutes(15);
        camp.GetOrCreateKrynnWorld().SetRestInterruption(1, 100);
        screen.ActivateHotkey('F');

        screen.TickRest();

        Assert.Equal(
            CampRestMessageKind.Interrupted,
            screen.RestMessage!.Kind);
        Assert.Equal(9, cleric.CurrentHitPoints);
        Assert.Equal(4, camp.RestTime.Minutes);

        screen.AdvanceRestMessage();

        Assert.True(screen.RestInterrupted);
        Assert.True(screen.ExitRequested);
        Assert.Equal(9, cleric.CurrentHitPoints);
        Assert.Equal(4, camp.RestTime.Minutes);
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
    public void MemorizeAndScribeSelectExactSpellEntries()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            CharacterClass.Cleric);
        mage.Progression.SetClassLevel(0, 1);
        mage.Abilities[Ability.Wisdom] = new(10, 10);
        mage.SpellSlots.Set(0, 1, 1);
        mage.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        var memorizeCamp = new CampSession(new Party([mage]));
        var memorize = new CampScreenSession(
            memorizeCamp,
            new FixedRandom());

        memorize.MoveSelection(2);
        memorize.Activate();
        memorize.MoveSelection(1);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
        memorize.Activate();
        // camp.pas:484-485: Exit ends the choosing, then the pending list
        // and its prompt (lines 501-506).
        ChooseMemorizeExit(memorize);
        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            memorize.Mode);
        memorize.Activate();

        Assert.NotNull(mage.Spells.Memorized
            .Single(slot => slot?.Spell == new SpellId(SpellKind.BlessCleric)));

        var cleric = CreateCharacter(
            2,
            "Cleric",
            CharacterClass.Mage);
        cleric.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(
            cleric,
            0);
        cleric.Abilities[Ability.Intelligence] = new(10, 10);
        cleric.SpellSlots.Set(3, 1, 1);
        cleric.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.BurningHands), false),
                new(new(0), false),
                new(new(0), false)))
            {
                UnidentifiedMask = 0x20,
            });
        var scribe = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        scribe.MoveSelection(2);
        scribe.Activate();
        scribe.MoveSelection(2);
        scribe.Activate();
        Assert.Equal(CampScreenMode.Scribe, scribe.Mode);
        scribe.Activate();
        scribe.Type('E');
        Assert.Equal(
            CampScreenMode.ScribeConfirm,
            scribe.Mode);
        scribe.Activate();

        var scroll = Assert.IsType<ScrollData>(
            cleric.Inventory[0].Variant);
        Assert.True(scroll.First.Pending);
    }

    [Fact]
    public void MemorizeConfirmsExistingAndNewPendingSelections()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        cleric.Spells.SetKnown(new(SpellKind.Curse), true);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        cleric.Spells.SetMemorized(0, new(SpellKind.BlessCleric), pending: true);

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(
            CampScreenMode.MemorizePendingConfirm,
            screen.Mode);
        // camp.pas:468: SpellMenu(5, 0) waits in MenuVertical; Exit
        // leaves it and YesNoMenu follows.
        Assert.NotNull(screen.PendingMenu);
        screen.Activate();
        Assert.Null(screen.PendingMenu);
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Null(cleric.Spells.Memorized[0]);

        screen.Activate();
        screen.Activate();
        // camp.pas:484-485: Exit ends the choosing.
        ChooseMemorizeExit(screen);
        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            screen.Mode);
        // camp.pas:505: the list again, then the prompt.
        Assert.NotNull(screen.PendingMenu);
        screen.Activate();
        Assert.Null(screen.PendingMenu);
        screen.Activate();
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Contains(
            cleric.Spells.Memorized,
            slot => slot?.Pending == true);
    }

    // DKK camp.pas:433-482 (CA-7): the shared lists. Memorize's list says "Choose Spell:" and Memorize; choosing a spell on it
    // memorizes it; the pending list says "spells OK? " and Keep, and leaving it without Keep clears the pending spells.
    [Fact]
    public void TheSharedMemorizeListChoosesAndKeeps()
    {
        var cleric = CreateCharacter(1, "Cleric", CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        var screen = new CampScreenSession(new CampSession(new Party([cleric])), new FixedRandom());
        cleric.Spells.SetMemorized(0, new(SpellKind.BlessCleric), pending: true);
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.MemorizePendingConfirm, screen.Mode);
        var pending = screen.SharedSpells!;
        Assert.Equal("spells OK? ", pending.Query);
        Assert.Equal("Keep", pending.Word);
        Assert.Equal(22, pending.BottomRow);

        screen.AnswerSharedKeep(false);

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Null(cleric.Spells.Memorized[0]);
        var choose = screen.SharedSpells!;
        Assert.Equal("Choose Spell:", choose.Query);
        Assert.Equal("Memorize", choose.Word);
        Assert.Equal(15, choose.BottomRow);
        var line = choose.Rows.ToList().FindIndex(row => !row.Heading);

        screen.ChooseSharedSpell(line, 0);

        Assert.Contains(cleric.Spells.Memorized, slot => slot?.Pending == true);
        screen.LeaveSharedSpellList(line, 0);
        Assert.Equal(CampScreenMode.MemorizeConfirm, screen.Mode);
        screen.AnswerSharedKeep(true);
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Contains(cleric.Spells.Memorized, slot => slot?.Pending == true);
    }

    // CoK camp.pas:463-470 and DKK 447-452: keeping the pending spells on the first list goes back to the Magic menu.
    [Fact]
    public void KeepingThePendingSpellsReturnsToTheMagicMenu()
    {
        var cleric = CreateCharacter(1, "Cleric", CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        var screen = new CampScreenSession(new CampSession(new Party([cleric])), new FixedRandom());
        cleric.Spells.SetMemorized(0, new(SpellKind.BlessCleric), pending: true);
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        screen.AnswerSharedKeep(true);

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.Contains(cleric.Spells.Memorized, slot => slot?.Pending == true);
    }

    [Fact]
    public void MemorizeUsesTheNewGameRobeBonusWithoutALoadedWorld()
    {
        // The source always has zone 0; a new game sets $4CF9 to 2
        // (gameinit.pas:122), so a robe-1 mage has two bonus spells
        // (camp.pas:358-365). Each magic-user spell memorized past the
        // level's slots takes one (lines 366-376), and the bonus lets the
        // choice through (lines 488-490).
        var mage = new Character(
            new(
                new(1),
                "Mage",
                Race.Human,
                CharacterClass.Mage,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        mage.Progression.SetClassLevel(5, 1);
        // magic.pas:ClassCanCastSpell: class 3 needs Intelligence above 8.
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, 1);
        mage.Spells.SetKnown(new(SpellKind.MagicMissile), true);
        var camp = new CampSession(new Party([mage]));
        var screen = new CampScreenSession(camp, new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains("     Bonus Spells: 2", screen.MemorizeSlotLines);

        screen.Activate();
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains("     Bonus Spells: 1", screen.MemorizeSlotLines);
        Assert.Equal(
            2,
            mage.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.MagicMissile)));
        Assert.NotNull(camp.WorldState);

        // The last bonus spell, then none: the Bonus Spells line goes
        // (camp.pas:399) and a further choice memorizes nothing.
        screen.Activate();
        Assert.DoesNotContain(
            screen.MemorizeSlotLines,
            line => line.StartsWith("     Bonus Spells:"));
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Equal(
            3,
            mage.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.MagicMissile)));
    }

    [Fact]
    public void MemorizeKeepsNormalSpellAvailableUntilSlotsFill()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();
        screen.Activate();

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains(
            screen.Options,
            option => option.StartsWith("Bless"));
        screen.Activate();
        Assert.Equal(
            2,
            cleric.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.BlessCleric)));

        // camp.pas:477-501 with magic.pas:742-745: a full level stays in
        // the list, and choosing it again memorizes nothing; only Exit
        // ends the choosing.
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains(
            screen.Options,
            option => option.StartsWith("Bless"));
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Equal(
            2,
            cleric.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.BlessCleric)));
    }

    // CoK camp.pas:297 and DKK camp.pas:285 SpellMenu(0, 1): the memorized spells under "Choose Spell:" with the word Cast.
    [Fact]
    public void TheSharedCastListChoosesAndLeaves()
    {
        var caster = CreateCharacter(1, "Cleric", CharacterClass.Cleric);
        caster.Progression.SetClassLevel(0, 1);
        caster.Abilities[Ability.Wisdom] = new(10, 10);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = CreateCharacter(2, "Target");
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        var screen = new CampScreenSession(new CampSession(new Party([caster, target])), new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();

        var list = screen.SharedSpells!;
        Assert.Equal("Choose Spell:", list.Query);
        Assert.Equal("Cast", list.Word);
        Assert.Equal(22, list.BottomRow);
        var line = list.Rows.ToList().FindIndex(row => !row.Heading);

        screen.ChooseSharedSpell(line, 0);

        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        screen.Cancel();
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        var again = screen.SharedSpells!;
        screen.LeaveSharedSpellList(line, 0);
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.NotNull(again);
    }

    [Fact]
    public void CastSpellMenuUsesTitleInsetAndSpellsInMemoryTitle()
    {
        // camp.pas:295 NoncombatCastMenu calls SpellMenu(0, 1): menu
        // type 0 is "in Memory" (viewchar.pas:1127) and selection type 1
        // draws DrawTitleInset, not DrawMemorizeFrame (lines 1139-1144).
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
        var screen = new CampScreenSession(
            new CampSession(new Party([caster, target])),
            new FixedRandom());

        Assert.Null(screen.SpellMenuTitle);
        screen.MoveSelection(2);
        screen.Activate();
        Assert.Null(screen.SpellMenuTitle);
        screen.Activate();

        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.Equal("Spells in Memory", screen.SpellMenuTitle);
        Assert.True(screen.SpellMenuUsesTitleInset);

        // magic.pas:888-890 NoncombatCastTargetMenu: a targeting-2
        // spell calls DisplayNoncombatInterface, which redraws the camp
        // screen over the spell list (charhlp.pas:1538-1543) before
        // SelectChar, so no spell menu title remains.
        screen.Activate();
        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        Assert.Null(screen.SpellMenuTitle);
        Assert.False(screen.SpellMenuUsesTitleInset);
    }

    [Fact]
    public void MemorizeAndScribeSpellMenusUseSourceTitlesAndFrames()
    {
        // camp.pas:483 SpellMenu(1, 2): "in Grimoire" on the memorize
        // frame; camp.pas:505 SpellMenu(5, 0): "to Memorize" on the
        // title inset (viewchar.pas:1126-1144).
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        var memorize = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        memorize.MoveSelection(2);
        memorize.Activate();
        memorize.MoveSelection(1);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
        Assert.Equal("Spells in Grimoire", memorize.SpellMenuTitle);
        Assert.False(memorize.SpellMenuUsesTitleInset);
        memorize.Activate();
        ChooseMemorizeExit(memorize);
        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            memorize.Mode);
        Assert.Equal("Spells to Memorize", memorize.SpellMenuTitle);
        Assert.True(memorize.SpellMenuUsesTitleInset);

        // camp.pas:547 SpellMenu(3, 3): "on Scrolls"; camp.pas:594
        // SpellMenu(6, 0): "to Scribe"; both on the title inset.
        var mage = CreateCharacter(
            2,
            "Mage",
            CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(
            mage,
            0);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, 1);
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.BurningHands), false),
                new(new(0), false),
                new(new(0), false)))
            {
                UnidentifiedMask = 0x20,
            });
        var scribe = new CampScreenSession(
            new CampSession(new Party([mage])),
            new FixedRandom());

        scribe.MoveSelection(2);
        scribe.Activate();
        scribe.MoveSelection(2);
        scribe.Activate();
        Assert.Equal(CampScreenMode.Scribe, scribe.Mode);
        Assert.Equal("Spells on Scrolls", scribe.SpellMenuTitle);
        Assert.True(scribe.SpellMenuUsesTitleInset);
        scribe.Activate();
        scribe.Type('E');
        Assert.Equal(CampScreenMode.ScribeConfirm, scribe.Mode);
        Assert.Equal("Spells to Scribe", scribe.SpellMenuTitle);
        Assert.True(scribe.SpellMenuUsesTitleInset);
    }

    // DKK camp.pas:489-566: Scribe's list says "Choose Spell:" and Scribe; after the choosing a view-only list of the pending spells
    // (no words but Exit), then "scribe these spells? " with Yes as the default.
    [Fact]
    public void TheSharedScribeListsAndQuestion()
    {
        var mage = CreateCharacter(2, "Mage", CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(mage, 0);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, 1);
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.BurningHands), false),
                new(new(0), false),
                new(new(0), false)))
            {
                UnidentifiedMask = 0x20,
            });
        var scribe = new CampScreenSession(new CampSession(new Party([mage])), new FixedRandom());
        scribe.MoveSelection(2);
        scribe.Activate();
        scribe.MoveSelection(2);
        scribe.Activate();

        var choose = scribe.SharedSpells!;
        Assert.Equal(("Choose Spell:", "Scribe", 22), (choose.Query, choose.Word, choose.BottomRow));
        var line = choose.Rows.ToList().FindIndex(row => !row.Heading);
        scribe.ChooseSharedSpell(line, 0);
        scribe.LeaveSharedSpellList(line, 0);

        Assert.Equal(CampScreenMode.ScribeConfirm, scribe.Mode);
        var list = scribe.SharedSpells!;
        Assert.Equal(string.Empty, list.Word);
        Assert.Null(scribe.SharedQuestion);
        scribe.EndSharedViewList();
        Assert.Null(scribe.SharedSpells);
        Assert.Equal(("scribe these spells? ", 0), scribe.SharedQuestion!.Value);
        scribe.ChooseYesNo(true);
        Assert.Equal(CampScreenMode.Magic, scribe.Mode);
        var scroll = Assert.IsType<ScrollData>(mage.Inventory[0].Variant);
        Assert.True(scroll.First.Pending);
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

        Assert.Equal(CampScreenMode.Magic, cast.Mode);
        Assert.Contains(
            "cannot cast spells in this area",
            cast.Status);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), cleric.Spells.Memorized[0]?.Spell);

        var memorize = new CampScreenSession(camp, new FixedRandom());
        memorize.MoveSelection(2);
        memorize.Activate();
        memorize.MoveSelection(1);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
    }

    [Fact]
    public void CastSelectsExactMemorizedSourceAndPartyTarget()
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
        var screen = new CampScreenSession(
            new CampSession(new Party([caster, target])),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        screen.Activate();

        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.True(target.CurrentHitPoints > 1);
        Assert.All(
            caster.Spells.Memorized,
            slot => Assert.True(
                slot is null || slot.Pending || slot.Spell != new SpellId(SpellKind.CureLightWounds)));
        Assert.Collection(
            screen.CastMessages,
            message =>
            {
                Assert.True(message.Cast);
                Assert.Equal("Cleric", message.Character);
            },
            message =>
            {
                Assert.False(message.Cast);
                Assert.Equal("Target", message.Character);
                Assert.Equal(
                    "is partially healed",
                    message.Detail);
            });

        screen.AdvanceCastMessage();
        screen.AdvanceCastMessage();
        Assert.Empty(screen.CastMessages);
    }

    [Fact]
    public void CampCastOfTheLastUntargetedSpellReturnsToTheMagicMenu()
    {
        // camp.pas:294-305: with nothing left SpellMenu returns 0 and the
        // loop ends. Bless asks for no target, so the cast runs straight
        // from the list.
        var (caster, _, camp) = CreateMapCastParty();
        caster.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        var screen = new CampScreenSession(camp, new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);

        screen.Activate();

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        // magic.pas:941-985: nothing is printed after the cast's messages.
        Assert.Equal(string.Empty, screen.Status);
        while (screen.CastMessages.Count > 0)
        {
            screen.AdvanceCastMessage();
        }
        screen.Activate();
    }

    [Fact]
    public void CampCastListHasHeadingsAndOpensOnTheLastSpell()
    {
        // camp.pas:295 SpellMenu(0, 1, ...): MenuVertical lists each level
        // under its heading, the spells two spaces in with (n) repeat
        // counts (magic.pas:655-660), and Cast then Exit (magic.pas:509,
        // 521). SOURCE DEFECT: with idx 0 on a heading, Inc(idx) and
        // MoveLine(False) wrap up to the page's last line
        // (menucore.pas:668-669, 582-590), so the highlight opens on the
        // last spell.
        var (caster, _, camp) = CreateMapCastParty();
        var (levelOne, levelTwo) = CasterSpellsOfLevels(caster);
        caster.Spells.SetMemorized(0, levelOne);
        caster.Spells.SetMemorized(1, levelOne);
        caster.Spells.SetMemorized(2, levelTwo);

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        var menu = screen.CastMenu!;
        Assert.Equal(
            [
                SpellMenuRow.Header(1).LevelName,
                $"  {KnownSpellNames.Get(levelOne)} (2)",
                SpellMenuRow.Header(2).LevelName,
                $"  {KnownSpellNames.Get(levelTwo)}",
            ],
            menu.Members.Select(member => member.Text));
        Assert.Equal("Cast Exit", screen.CastCommands!.Text);
        Assert.Equal(3, menu.Selection);
        Assert.Equal(1, screen.CastListSelection);

        // Up skips the heading back to the first spell (menucore.pas:
        // 698, 614-634).
        screen.MoveSelection(-1);
        Assert.Equal(1, menu.Selection);
        Assert.Equal(0, screen.CastListSelection);
    }

    [Fact]
    public void CampCastListPagesWithNextAndPrev()
    {
        // 18-row window (magic.pas:523). menucore.pas:685-693 offers Next
        // while members remain and Prev past the leading labels; N and P
        // turn a page whether or not they are offered (lines 703-705) and
        // Page Down and Page Up only when offered (lines 700-701).
        var (caster, _, camp) = CreateMapCastParty();
        MemorizeManyCasterSpells(caster, 24);
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);
        var menu = screen.CastMenu!;
        Assert.True(menu.Members.Count > CampScreenSession.CastMenuRows);
        Assert.Equal("Cast Next Exit", screen.CastCommands!.Text);

        screen.MoveDisplayPage(-1);
        Assert.Equal(0, menu.FirstVisible);

        screen.MoveDisplayPage(1);
        Assert.True(menu.FirstVisible > 0);
        Assert.Equal("Cast Prev Exit", screen.CastCommands.Text);
        var spell = screen.CastListSelection;
        Assert.InRange(spell, 0, 23);

        screen.Type('p');
        Assert.Equal(0, menu.FirstVisible);
        Assert.Equal("Cast Next Exit", screen.CastCommands.Text);

        screen.Type('P');
        Assert.Equal(0, menu.FirstVisible);
    }

    [Fact]
    public void CampCastKeepsTheHighlightAfterACast()
    {
        // camp.pas:287-305: menuIndex is kept between the passes of the
        // NoncombatCastMenu loop, so after a cast the list opens on the
        // spell just cast, not on the last line again.
        var (caster, target, camp) = CreateMapCastParty();
        var (_, levelTwo) = CasterSpellsOfLevels(caster);
        // Cure Light Wounds twice and a level-2 spell: the cast leaves one
        // Cure Light Wounds in the list.
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        caster.Spells.SetMemorized(1, new(SpellKind.CureLightWounds));
        caster.Spells.SetMemorized(2, levelTwo);
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);
        Assert.Equal(3, screen.CastMenu!.Selection);
        screen.MoveSelection(-1);
        Assert.Equal(1, screen.CastMenu.Selection);

        screen.Activate();
        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.True(target.CurrentHitPoints > 1);
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.Equal(1, screen.CastMenu!.Selection);
        Assert.Equal(0, screen.CastListSelection);
    }

    [Fact]
    public void CampCastExitHotkeyAndRightArrowEndTheList()
    {
        // magic.pas:SpellSelection returns 0 for E (line 533), and
        // MenuHorizontal's Left/Right wrap over the options
        // (menucore.pas:253-264).
        var (_, _, camp) = CreateMapCastParty();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);
        Assert.Equal(0, screen.CastActionSelection);

        screen.MoveCastAction(1);
        Assert.Equal(1, screen.CastActionSelection);
        screen.MoveCastAction(1);
        Assert.Equal(0, screen.CastActionSelection);

        screen.Type('E');
        Assert.True(screen.MapCommandEnded);
    }

    [Fact]
    public void MemorizeListUsesAnElevenRowWindowWithPaging()
    {
        // magic.pas:SpellSelection(2) ends the window at row 15 (line
        // 496), so it holds 11 rows; menucore.pas:685-693 offers Next
        // while members remain, and N and P turn pages (lines 703-705).
        // SOURCE DEFECT: the highlight opens on the page's last spell
        // (menucore.pas:668-669).
        var screen = OpenMemorizeWithManySpells();
        var menu = screen.SpellMenu!;

        Assert.Equal(11, menu.Rows);
        Assert.True(menu.Members.Count > 11);
        Assert.Equal("Memorize Next Exit", screen.SpellCommands!.Text);
        var lastOnPage = Enumerable.Range(0, 11)
            .Last(index => !menu.Members[index].IsLabel);
        Assert.Equal(lastOnPage, menu.Selection);

        screen.Type('n');
        Assert.True(menu.FirstVisible > 0);
        Assert.Contains("Prev", screen.SpellCommands.Text);
        screen.Type('p');
        Assert.Equal(0, menu.FirstVisible);
        screen.MoveDisplayPage(-1);
        Assert.Equal(0, menu.FirstVisible);
        screen.MoveDisplayPage(1);
        Assert.True(menu.FirstVisible > 0);
    }

    [Fact]
    public void MemorizeKeepsItsPageAfterMemorizingASpell()
    {
        // camp.pas:483: SpellMenu(1, 2, menuIndex, ...) is called again
        // after each spell with menuIndex and firstVisibleIndex kept.
        var screen = OpenMemorizeWithManySpells();
        screen.Type('n');
        var first = screen.SpellMenu!.FirstVisible;
        Assert.True(first > 0);

        screen.Activate();

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Equal(first, screen.SpellMenu!.FirstVisible);
    }

    [Fact]
    public void ScribeListUsesAnEighteenRowWindowWithPaging()
    {
        // magic.pas:SpellSelection(3): rows 5-22 (line 499), Scribe then
        // Next and Prev, and Exit (line 516).
        var mage = CreateCharacter(
            2,
            "Mage",
            CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(mage, 0);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, 1);
        var spells = KnownSpellDefinitions.All
            .Where(definition => MagicSpellRules.ClassCanCastSpell(
                mage,
                definition.Id,
                false))
            .Select(definition => definition.Id)
            .Take(24)
            .ToArray();
        Assert.Equal(24, spells.Length);
        for (var scroll = 0; scroll < 8; scroll++)
        {
            mage.AddItem(new(
                new(scroll + 1),
                "Scroll",
                new(40),
                new ScrollData(
                    new(spells[scroll * 3], false),
                    new(spells[scroll * 3 + 1], false),
                    new(spells[scroll * 3 + 2], false)))
                {
                    UnidentifiedMask = 0x20,
                });
        }
        var screen = new CampScreenSession(
            new CampSession(new Party([mage])),
            new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();
        Assert.Equal(CampScreenMode.Scribe, screen.Mode);
        var menu = screen.SpellMenu!;

        Assert.Equal(18, menu.Rows);
        Assert.True(menu.Members.Count > 18);
        Assert.Equal("Scribe Next Exit", screen.SpellCommands!.Text);
        screen.Type('N');
        Assert.Equal("Scribe Prev Exit", screen.SpellCommands.Text);
        screen.Type('E');
    }

    [Fact]
    public void ScribingSeveralSpellsMarksEachAndStaysUntilExit()
    {
        // camp.pas:546-583: the list is rebuilt after each choice with
        // " *" on marked spells (magic.pas:AddScrollSpellLine), the
        // highlight does not move, and only Exit ends the choosing.
        var mage = CreateCharacter(2, "Mage", CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(mage, 0);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, 3);
        var spells = KnownSpellDefinitions.All
            .Where(definition => definition.Level == 1 &&
                MagicSpellRules.ClassCanCastSpell(mage, definition.Id, false))
            .Select(definition => definition.Id)
            .Take(3)
            .ToArray();
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(spells[0], false),
                new(spells[1], false),
                new(spells[2], false)))
            {
                UnidentifiedMask = 0x20,
            });
        var screen = new CampScreenSession(
            new CampSession(new Party([mage])),
            new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(2);
        screen.Activate();

        // The list opens on its last spell (menucore.pas:668-669).
        screen.Activate();
        Assert.Equal(CampScreenMode.Scribe, screen.Mode);
        Assert.Equal(2, screen.Selection);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.Scribe, screen.Mode);
        Assert.Equal(0, screen.Selection);
        Assert.Equal(
            [true, false, true],
            screen.SpellMenu!.Members
                .Where(member => !member.IsLabel)
                .Select(member => member.Text.StartsWith(" *", StringComparison.Ordinal)));
        screen.Type('E');
        Assert.Equal(CampScreenMode.ScribeConfirm, screen.Mode);
        Assert.Equal(2, screen.SpellEntries.Count);
    }

    [Fact]
    public void MemorizeWithAKnownLevelSevenSpellDoesNotCrash()
    {
        // Restoration (spell 56) is cleric class 0 but level 7, and
        // slots is array[0..3, 1..5] (types.pas:336), so camp.pas:248-250
        // SpellSlotsRemaining would read past its row. SOURCE DEFECT: the
        // port rejects it (docs/krynn/cok/reference/camp-notes.md) instead of
        // reading out of bounds. It stays listed after another spell is
        // memorized (magic.pas:742-745 keeps every castable known spell).
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(SpellKind.BlessCleric), true);
        cleric.Spells.SetKnown(new(SpellKind.Restoration), true);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains(
            screen.SpellEntries,
            entry => entry.Spell == new SpellId(SpellKind.Restoration));
        // The highlight opens on the last spell, Restoration; move up to
        // the level 1 spell.
        screen.MoveSelection(-1);
        Assert.Equal(new SpellId(SpellKind.BlessCleric), screen.SpellEntries[screen.Selection].Spell);

        screen.Activate();

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Equal(
            1,
            cleric.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.BlessCleric)));
        Assert.Contains(
            screen.SpellEntries,
            entry => entry.Spell == new SpellId(SpellKind.Restoration));
    }

    // menucore.pas:253-264: Left wraps the command row to Exit, its last
    // command; Enter takes it.
    private static void ChooseMemorizeExit(CampScreenSession screen)
    {
        screen.MoveMemorizeAction(-1);
        screen.Activate();
    }

    private static CampScreenSession OpenPendingMemorizeList(
        int pendingSpells)
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        for (var level = 1; level <= 5; level++)
        {
            cleric.SpellSlots.Set(0, (byte)level, 9);
        }
        var castable = KnownSpellDefinitions.All
            .Where(definition => definition.CastClass == 0 &&
                definition.Level is >= 1 and <= 5 &&
                MagicSpellRules.ClassCanCastSpell(
                cleric,
                definition.Id,
                false))
            .Take(pendingSpells)
            .ToArray();
        Assert.Equal(pendingSpells, castable.Length);
        for (var slot = 0; slot < pendingSpells; slot++)
        {
            cleric.Spells.SetKnown(castable[slot].Id, true);
        }
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        for (var slot = 0; slot < pendingSpells; slot++)
        {
            cleric.Spells.SetMemorized(
                slot,
                castable[slot].Id,
                pending: true);
        }
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(
            CampScreenMode.MemorizePendingConfirm,
            screen.Mode);
        return screen;
    }

    [Fact]
    public void PendingMemorizeListIsAnEighteenRowMenuWithPaging()
    {
        // camp.pas:468 SpellMenu(5, 0) -> SpellSelection(0, idx):
        // bottomRow 22 (magic.pas:497-500), no query or command, so the
        // row is only Next, Prev and Exit (menucore.pas:674-684).
        var screen = OpenPendingMemorizeList(24);
        var menu = screen.PendingMenu!;

        Assert.Equal(18, menu.Rows);
        Assert.True(menu.Members.Count > 18);
        Assert.Equal("Next Exit", screen.PendingCommands!.Text);
        Assert.Equal(CampScreenMode.MemorizePendingConfirm, screen.Mode);

        screen.Type('N');
        Assert.Equal("Prev Exit", screen.PendingCommands!.Text);
        Assert.True(menu.FirstVisible > 0);
        screen.Type('P');
        Assert.Equal("Next Exit", screen.PendingCommands!.Text);
        Assert.Equal(0, menu.FirstVisible);
    }

    [Fact]
    public void PendingMemorizeListHoldsThePromptUntilItIsLeft()
    {
        var screen = OpenPendingMemorizeList(3);

        // N would pick No at the prompt; here it is Next, so only Exit
        // is offered and nothing changes.
        Assert.False(screen.ActivateHotkey('N'));
        screen.Type('N');
        Assert.Equal(CampScreenMode.MemorizePendingConfirm, screen.Mode);
        Assert.NotNull(screen.PendingMenu);

        screen.Type('E');
        Assert.Null(screen.PendingMenu);
        Assert.NotNull(screen.PendingListWindow);
        Assert.Equal(CampScreenMode.MemorizePendingConfirm, screen.Mode);
        Assert.Equal(["Yes", "No"], screen.Options);
    }

    [Fact]
    public void PendingMemorizeListLeavesOnEscape()
    {
        var screen = OpenPendingMemorizeList(3);

        screen.Cancel();

        Assert.Null(screen.PendingMenu);
        Assert.Equal(CampScreenMode.MemorizePendingConfirm, screen.Mode);
    }

    [Fact]
    public void PendingMemorizeListCountsRepeatedSpells()
    {
        // magic.pas:662-668: a spell listed more than once shows " (n)".
        var screen = OpenPendingMemorizeList(2);
        var cleric = screen.Session.Party.Current!;
        var repeated = cleric.Spells.Memorized
            .First(slot => slot is not null)!.Spell;
        var reopened = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        for (var slot = 0; slot < 3; slot++)
        {
            cleric.Spells.SetMemorized(slot, repeated, pending: true);
        }
        reopened.MoveSelection(2);
        reopened.Activate();
        reopened.MoveSelection(1);
        reopened.Activate();

        Assert.Single(
            reopened.PendingMenu!.Members,
            member => member.Text.EndsWith(" (3)"));
    }

    private static CampScreenSession OpenMemorizeWithManySpells()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        for (var level = 1; level <= 5; level++)
        {
            cleric.SpellSlots.Set(0, (byte)level, 3);
        }
        foreach (var definition in KnownSpellDefinitions.All.Where(
                     definition => definition.CastClass == 0 &&
                         definition.Level is >= 1 and <= 5 &&
                         MagicSpellRules.ClassCanCastSpell(
                             cleric,
                             definition.Id,
                             false)))
        {
            cleric.Spells.SetKnown(definition.Id, true);
        }
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        return screen;
    }

    private static (SpellId LevelOne, SpellId LevelTwo)
        CasterSpellsOfLevels(Character caster)
    {
        var castable = KnownSpellDefinitions.All
            .Where(definition => MagicSpellRules.ClassCanCastSpell(
                caster,
                definition.Id,
                false))
            .ToArray();
        return (
            castable.First(definition => definition.Level == 1).Id,
            castable.First(definition => definition.Level == 2).Id);
    }

    private static void MemorizeManyCasterSpells(
        Character caster,
        int count)
    {
        var castable = KnownSpellDefinitions.All
            .Where(definition => MagicSpellRules.ClassCanCastSpell(
                caster,
                definition.Id,
                false))
            .Take(count)
            .ToArray();
        Assert.Equal(count, castable.Length);
        for (var slot = 0; slot < count; slot++)
        {
            caster.Spells.SetMemorized(slot, castable[slot].Id);
        }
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
    public void MapCastOpensTheSpellListWithoutEnteringCamp()
    {
        // explore.pas, lines 346-349 call Camp.NoncombatCastMenu from the
        // map: no PrimeCamp, straight to SpellMenu(0, 1)
        // (camp.pas:293-295).
        var (_, _, camp) = CreateMapCastParty();

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        Assert.False(camp.IsActive);
        Assert.False(screen.ExitRequested);
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.Equal("Spells in Memory", screen.SpellMenuTitle);
        Assert.False(screen.MapCommandEnded);
        Assert.True(screen.MapCommandRedraw);
    }

    [Fact]
    public void MapCastOfTheLastSpellEndsWithNoSpellsMemorized()
    {
        // camp.pas:294-305: after CastSpell the loop shows SpellMenu
        // again; with nothing left it returns 0 with notEmpty False, so
        // 'has no spells memorized' is printed and the loop ends.
        var (caster, target, camp) = CreateMapCastParty();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        screen.Activate();
        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.True(target.CurrentHitPoints > 1);
        Assert.True(screen.MapCommandEnded);
        Assert.Equal("has no spells memorized", screen.MapCommandEndMessage);
        Assert.True(screen.MapCommandRedraw);
        Assert.Equal(2, screen.CastMessages.Count);
        Assert.False(camp.IsActive);
        Assert.All(
            caster.Spells.Memorized,
            slot => Assert.True(
                slot is null || slot.Pending || slot.Spell != new SpellId(SpellKind.CureLightWounds)));
    }

    [Fact]
    public void MapCastTargetExitReturnsToTheSpellList()
    {
        // charhlp.pas:SelectChar Exit casts nothing; NoncombatCastMenu
        // shows its list again (camp.pas:294-305).
        var (_, _, camp) = CreateMapCastParty();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        screen.Activate();
        screen.Cancel();

        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.False(screen.MapCommandEnded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MapCastExitOrEscapeEndsWithoutAMessage(bool escape)
    {
        // camp.pas:296-307: SpellMenu returns 0 with notEmpty True, so
        // needsRedraw is set, nothing is printed and the loop ends.
        var (caster, _, camp) = CreateMapCastParty();
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        if (escape)
        {
            screen.Cancel();
        }
        else
        {
            screen.MoveCastAction(1);
            screen.Activate();
        }

        Assert.True(screen.MapCommandEnded);
        Assert.Null(screen.MapCommandEndMessage);
        Assert.True(screen.MapCommandRedraw);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), caster.Spells.Memorized[0]?.Spell);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void MapCastWithNothingMemorizedPrintsNoSpellsMemorized()
    {
        // camp.pas:300-305 on the first pass: needsRedraw stays False.
        var caster = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        caster.Progression.SetClassLevel(0, 1);
        var screen = new CampScreenSession(
            new CampSession(new Party([caster])),
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        Assert.True(screen.MapCommandEnded);
        Assert.Equal("has no spells memorized", screen.MapCommandEndMessage);
        Assert.False(screen.MapCommandRedraw);
        Assert.Empty(screen.CastMessages);
    }

    [Fact]
    public void MapCastInAnAntiMagicAreaPrintsTheRefusal()
    {
        // camp.pas:263-264, 277, 293: CanDoSpellActivity(1) prints the
        // reason and the spell list never shows.
        var (_, _, camp) = CreateMapCastParty();
        var world = camp.GetOrCreateKrynnWorld();
        BinaryPrimitives.WriteUInt16LittleEndian(
            world.Zone0Storage.Span.Slice(0x1CA, sizeof(ushort)),
            1);
        camp.RestoreWorldState(world);

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            mapCommand: CampMapCommand.Cast);

        Assert.True(screen.MapCommandEnded);
        Assert.Equal(
            "cannot cast spells in this area",
            screen.MapCommandEndMessage);
        Assert.False(screen.MapCommandRedraw);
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
        Assert.Null(screen.MapCommandEndMessage);
        Assert.True(screen.MapCommandRedraw);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void MapViewItemUseCastsAndReturnsToTheItemMenu()
    {
        // viewchar.pas:523-526: outside combat UseItem leaves done False,
        // so the item menu returns and the view goes on.
        var mage = CreateCharacter(1, "Mage", CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.DetectMagicMage), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        });
        var screen = new CampScreenSession(
            new CampSession(new Party([mage])),
            new FixedRandom(),
            mapCommand: CampMapCommand.View);
        var view = screen.CharacterView!;
        screen.Type('I');
        screen.Type('U');

        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        Assert.False(screen.MapCommandEnded);
        screen.Cancel();

        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.False(screen.MapCommandEnded);
    }

    // CoK magic.pas:2182-2203 and DKK 2407-2430: Escape at the flame question asks "Abort spell? "; No asks the flame again, Yes ends
    // the spell, which is already used up, with no effect.
    [Fact]
    public void FireShieldAbortAsksAndLosesTheSpell()
    {
        var caster = CreateCharacter(1, "Mage", CharacterClass.Mage);
        caster.Progression.SetClassLevel(5, 1);
        caster.Abilities[Ability.Intelligence] = new(10, 10);
        caster.Spells.SetMemorized(0, new(SpellKind.FireShield));
        var screen = new CampScreenSession(new CampSession(new Party([caster])), new FixedRandom());
        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        screen.Activate();
        Assert.True(screen.SharedFlame);

        screen.ChooseFlame(null);
        Assert.False(screen.SharedFlame);
        Assert.Equal(("Abort spell? ", 1), screen.SharedQuestion);
        screen.ChooseYesNo(false);
        Assert.True(screen.SharedFlame);

        screen.ChooseFlame(null);
        screen.ChooseYesNo(true);

        Assert.False(caster.HasEffect(new EffectId(EffectKind.FireShieldHot)));
        Assert.False(caster.HasEffect(new EffectId(EffectKind.FireShieldCold)));
        Assert.All(caster.Spells.Memorized, slot => Assert.True(slot is null || slot.Pending || slot.Spell != new SpellId(SpellKind.FireShield)));
    }

    [Fact]
    public void CastPromptsForFireShieldFlameAndCombatOnlySpellLoss()
    {
        var caster = CreateCharacter(
            1,
            "Mage",
            CharacterClass.Mage);
        caster.Progression.SetClassLevel(5, 1);
        caster.Abilities[Ability.Intelligence] = new(10, 10);
        caster.Spells.SetMemorized(0, new(SpellKind.FireShield));
        var fireShield = new CampScreenSession(
            new CampSession(new Party([caster])),
            new FixedRandom());

        fireShield.MoveSelection(2);
        fireShield.Activate();
        fireShield.Activate();
        fireShield.Activate();
        Assert.Equal(
            CampScreenMode.CastFireShield,
            fireShield.Mode);
        fireShield.MoveSelection(1);
        fireShield.Activate();

        Assert.True(caster.HasEffect(new EffectId(EffectKind.FireShieldCold)));
        Assert.True(caster.HasEffect(new EffectId(EffectKind.ShockAttacker)));

        caster.Spells.SetMemorized(0, new(SpellKind.BurningHands));
        var combatOnly = new CampScreenSession(
            new CampSession(new Party([caster])),
            new FixedRandom());
        combatOnly.MoveSelection(2);
        combatOnly.Activate();
        combatOnly.Activate();
        combatOnly.Activate();

        Assert.Equal(
            CampScreenMode.CastCombatOnly,
            combatOnly.Mode);
        // magic.pas:922-927: the spell name, "can't be cast here..."
        // and YesNoMenu('Lose it? '), which highlights No first
        // (menucore.pas:747 horizontalChoice := 2).
        Assert.Equal(
            ("Burning Hands", "can't be cast here...", "Lose it? "),
            combatOnly.CombatOnlyPrompt);
        Assert.Equal(1, combatOnly.Selection);
        Assert.Equal(0, combatOnly.CastListSelection);
        // The shared Yes/No asks it, on No (DECIDED user 2026-12-24).
        Assert.Equal(("Lose it? ", 1), combatOnly.SharedQuestion);
        combatOnly.ChooseYesNo(true);
        Assert.All(
            caster.Spells.Memorized,
            slot => Assert.True(
                slot is null || slot.Pending || slot.Spell != new SpellId(SpellKind.BurningHands)));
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
    public void RestMenuOpensWithThePreparationTime()
    {
        // camp.pas:418-427 sets the rest time; gametime.pas:288-290
        // starts with the minutes field highlighted; camp.pas:1180-1183
        // puts the menu highlight on its first option.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);

        OpenRestMenu(screen);

        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
        Assert.Equal("00:04:15", screen.RestTime);
        Assert.Equal(
            RestTimeField.Minutes,
            screen.RestTimeDisplay!.Highlight);
        Assert.Equal(0, screen.RestActionSelection);
        Assert.Equal(
            ["Rest", "Days", "Hours", "Mins", "Add", "Subtract", "Exit"],
            screen.Options);
        Assert.True(screen.RestMenuVisible);
        Assert.False(screen.CampEntryMessageVisible);
        Assert.Equal(string.Empty, screen.Status);
    }

    [Fact]
    public void RestFromTheMagicMenuKeepsItsHighlight()
    {
        // camp.pas:728 does not reset horizontalChoice, so the rest
        // menu opens on its fifth option, as the Magic menu's Rest
        // was (menucore.pas:211-212). Exit leaves it at 7, past the
        // Magic menu's six options, so that menu restarts at 1.
        var (screen, _, _) = CreateRestScreen();
        screen.MoveSelection(2);
        screen.Activate();
        Assert.Equal(CampScreenMode.Magic, screen.Mode);

        screen.ActivateHotkey('R');

        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
        Assert.Equal(4, screen.RestActionSelection);
        screen.Activate();
        Assert.Equal("00:00:05", screen.RestTime);

        screen.Type('e');

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(0, screen.Selection);
    }

    [Fact]
    public void RestMenuArrowsMoveTheHighlightAndAdjustTheTime()
    {
        // menucore.pas:253-268: left and right move the highlight and
        // wrap. gametime.pas:291-296: up and down are Add and
        // Subtract, which leave the highlight alone.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);

        screen.MoveRestAction(-1);
        Assert.Equal(6, screen.RestActionSelection);
        screen.MoveSelection(1);
        Assert.Equal(0, screen.RestActionSelection);

        screen.AddRestTime();
        Assert.Equal("00:04:20", screen.RestTime);
        screen.SubtractRestTime();
        screen.SubtractRestTime();
        Assert.Equal("00:04:10", screen.RestTime);
        Assert.Equal(0, screen.RestActionSelection);
        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
    }

    [Fact]
    public void RestMenuHotkeysPickFieldsAndAdjustThem()
    {
        // gametime.pas:308-327; menucore.pas:399-409 moves the
        // highlight to the hotkey's option; menucore.pas:366-393 and
        // 411-417 turn 4/6 into highlight moves and 8/2 into the up
        // and down arrows.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);

        screen.Type('h');
        Assert.Equal(
            RestTimeField.Hours,
            screen.RestTimeDisplay!.Highlight);
        Assert.Equal(2, screen.RestActionSelection);
        screen.Type('a');
        Assert.Equal("00:05:15", screen.RestTime);
        Assert.Equal(4, screen.RestActionSelection);

        screen.Type('d');
        screen.Type('a');
        Assert.Equal("01:05:15", screen.RestTime);
        Assert.Equal(
            RestTimeField.Days,
            screen.RestTimeDisplay!.Highlight);

        screen.Type('m');
        screen.Type('s');
        Assert.Equal("01:05:10", screen.RestTime);
        Assert.Equal(5, screen.RestActionSelection);

        screen.Type('8');
        Assert.Equal("01:05:15", screen.RestTime);
        screen.Type('2');
        Assert.Equal("01:05:10", screen.RestTime);
        screen.Type('6');
        Assert.Equal(6, screen.RestActionSelection);
        screen.Type('4');
        Assert.Equal(5, screen.RestActionSelection);
        screen.Type(' ');
        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
    }

    [Fact]
    public void LeavingTheRestMenuDoesNotRest()
    {
        // gametime.pas:328 and 514-520: Exit or Escape skips the rest
        // loop; camp.pas:429 clears the rest time. The camp menu then
        // highlights option 7 after the Exit hotkey, and keeps the
        // highlight after Escape.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);

        screen.Type('E');

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(6, screen.Selection);
        Assert.True(camp.RestTime.IsZero);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);

        screen.MoveSelection(-3);
        screen.Activate();
        screen.Cancel();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(0, screen.Selection);
    }

    [Fact]
    public void RestShowsEffectHandlerMessages()
    {
        // gametime.pas:535 ages Slow Poison out on the first step;
        // EH-11 (user, 2026-12-25): KillCreature prints 'collapses from poison' with
        // PrintCreatureMessage (charhlp.pas:973-994) and pauses.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.CurrentHitPoints = 5;
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        cleric.AddEffect(new(KnownEffectIds.SlowPoison, 5, 1, 1));
        cleric.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        OpenRestMenu(screen);
        screen.Type('R');

        screen.TickRest();

        Assert.Equal(
            new CampRestMessage(
                CampRestMessageKind.CreatureMessage,
                "collapses from poison",
                "Cleric",
                false),
            screen.RestMessage);
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        screen.AdvanceRestMessage();
        // fxengine.pas:256-257, cbtmap.pas:529-531: CreatureDowned plays
        // soundIds[1] and pauses with the kill message still shown.
        Assert.Equal(
            new CampRestMessage(
                CampRestMessageKind.Sound,
                "collapses from poison",
                "Cleric",
                false,
                Sound: 5),
            screen.RestMessage);
        screen.AdvanceRestMessage();
        Assert.Null(screen.RestMessage);
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
    }

    [Fact]
    public void RestAnnouncesEachSpellWhenItsTimerRunsOut()
    {
        // gametime.pas:431-477: two level-1 spells need 4 hours and
        // two 15-minute timers: steps 51 and 54. gametime.pas:529-534
        // redraws the rest time every fifth step; gametime.pas:377-378
        // redraws it and pauses on each message.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        cleric.Spells.SetMemorized(1, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        Assert.Equal("00:04:30", screen.RestTime);

        screen.Type('R');

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        for (var step = 1; step <= 4; step++)
        {
            screen.TickRest();
            Assert.Equal("00:04:30", screen.RestTime);
            Assert.Equal(
                RestTimeField.Minutes,
                screen.RestTimeDisplay!.Highlight);
        }
        screen.TickRest();
        Assert.Equal("00:04:05", screen.RestTime);
        Assert.Null(screen.RestTimeDisplay!.Highlight);

        for (var step = 6; step <= 50; step++)
        {
            screen.TickRest();
            Assert.Null(screen.RestMessage);
        }
        screen.TickRest();

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.Equal(
            new CampRestMessage(
                CampRestMessageKind.SpellCompleted,
                "has memorized",
                "Cleric",
                false,
                "Cure Light Wounds"),
            screen.RestMessage);
        Assert.Equal("00:00:15", screen.RestTime);
        Assert.False(cleric.Spells.Memorized[0]!.Pending);
        Assert.True(cleric.Spells.Memorized[1]!.Pending);

        screen.TickRest();
        Assert.Equal("00:00:15", screen.RestTime);
        Assert.True(cleric.Spells.Memorized[1]!.Pending);

        screen.AdvanceRestMessage();
        Assert.Null(screen.RestMessage);
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        screen.TickRest();
        screen.TickRest();
        Assert.Null(screen.RestMessage);
        screen.TickRest();

        Assert.Equal(
            CampRestMessageKind.SpellCompleted,
            screen.RestMessage!.Kind);
        Assert.Equal("00:00:00", screen.RestTime);
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.False(cleric.Spells.Memorized[1]!.Pending);

        screen.AdvanceRestMessage();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(0, screen.Selection);
        Assert.Null(screen.RestTimeDisplay);
        Assert.Equal(string.Empty, screen.Status);
        Assert.False(screen.CampEntryMessageVisible);
        Assert.True(camp.IsActive);
        Assert.Equal(4, camp.Clock[GameClockUnit.Hour]);
        Assert.Equal(3, camp.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void PositionAndTimeKeepsThePreRestTimeUntilTheRestEnds()
    {
        // gametime.pas:484-557: CampRest never prints the line, so it
        // keeps the pre-rest time; camp.pas:430 prints it once the rest
        // is over.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');
        screen.TickRest();
        screen.TickRest();

        Assert.Equal(1, camp.Clock[GameClockUnit.TenMinutes]);
        Assert.EndsWith(" 00:00 camping", screen.PositionAndTime);

        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
            screen.AdvanceRestMessage();
        }

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.EndsWith(ClockText(camp), screen.PositionAndTime);
        Assert.DoesNotContain(" 00:00 ", screen.PositionAndTime);
    }

    [Fact]
    public void InterruptedRestStillPrintsPositionAndTime()
    {
        // camp.pas:428-430: RestForSpellPrep prints the line after
        // CampRest whether or not it was interrupted.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        camp.GetOrCreateKrynnWorld().SetRestInterruption(1, 100);
        OpenRestMenu(screen);
        screen.Type('R');
        screen.TickRest();

        Assert.Equal(
            CampRestMessageKind.Interrupted,
            screen.RestMessage!.Kind);
        Assert.EndsWith(" 00:00 camping", screen.PositionAndTime);

        screen.AdvanceRestMessage();

        Assert.True(screen.RestInterrupted);
        Assert.EndsWith(" 00:05 camping", screen.PositionAndTime);
    }

    [Fact]
    public void FixPrintsPositionAndTimeOnlyWhenNotInterrupted()
    {
        // camp.pas:1120-1126: an uninterrupted Fix prints the line after
        // healing; an interrupted one leaves the pre-rest time showing.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 9;
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        screen.ActivateHotkey('F');
        screen.TickRest();

        Assert.EndsWith(" 00:00 camping", screen.PositionAndTime);

        for (var i = 0; i < 200 && screen.Mode == CampScreenMode.Resting; i++)
        {
            screen.TickRest();
        }

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.EndsWith(" 00:10 camping", screen.PositionAndTime);

        var (interruptedScreen, interruptedCamp, interruptedCleric) =
            CreateRestScreen();
        interruptedCleric.MaximumHitPoints = 10;
        interruptedCleric.CurrentHitPoints = 9;
        interruptedCleric.SpellSlots.Set(0, 1, 1);
        interruptedCleric.Abilities[Ability.Wisdom] = new(10, 10);
        interruptedCamp.GetOrCreateKrynnWorld()
            .SetRestInterruption(1, 100);
        interruptedScreen.ActivateHotkey('F');
        interruptedScreen.TickRest();
        interruptedScreen.AdvanceRestMessage();

        Assert.True(interruptedScreen.RestInterrupted);
        Assert.Equal(5, interruptedCamp.Clock[GameClockUnit.Minute]);
        Assert.EndsWith(
            " 00:00 camping",
            interruptedScreen.PositionAndTime);
    }

    private static string ClockText(CampSession camp) =>
        $" {camp.Clock[GameClockUnit.Hour]:00}:" +
        $"{camp.Clock[GameClockUnit.TenMinutes] * 10 + camp.Clock[GameClockUnit.Minute]:00}" +
        " camping";

    [Fact]
    public void RestWithNoTimeEndsAtOnce()
    {
        // gametime.pas:520-521: the loop needs rest time left.
        var (screen, camp, _) = CreateRestScreen();
        OpenRestMenu(screen);
        Assert.Equal("00:00:00", screen.RestTime);

        screen.Type('R');
        screen.TickRest();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void KeyDuringRestAsksWhetherToStop()
    {
        // gametime.pas:522-527 checks for input before each step and
        // redraws the rest time; menucore.pas:747 highlights No. After
        // No the bottom line is cleared, and the rest goes on.
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');
        screen.TickRest();
        screen.TickRest();

        screen.InterruptRest();
        screen.TickRest();

        Assert.Equal(CampScreenMode.RestStopConfirm, screen.Mode);
        Assert.Equal(["Yes", "No"], screen.Options);
        Assert.Equal(1, screen.Selection);
        Assert.Equal("00:04:05", screen.RestTime);
        // Two steps of five minutes have run; the prompt takes none.
        Assert.Equal(1, camp.Clock[GameClockUnit.TenMinutes]);
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);

        screen.Type('n');

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.False(screen.RestMenuVisible);
        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
            screen.AdvanceRestMessage();
        }
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(1, screen.Selection);
        Assert.False(cleric.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void AnsweringYesStopsTheRest()
    {
        // gametime.pas:524-525; the key that was pending is read by
        // the Yes/No menu itself (menucore.pas:247-249).
        var (screen, camp, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');
        screen.TickRest();

        screen.Type('y');
        screen.TickRest();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Equal(0, screen.Selection);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
        Assert.True(camp.RestTime.IsZero);
        Assert.Equal(5, camp.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void EnterAsThePendingKeyTakesTheHighlightedNo()
    {
        // menucore.pas:359-363: Enter takes the highlighted option,
        // and menucore.pas:747 starts on No.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');

        screen.Activate();
        screen.TickRest();

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.False(screen.RestMenuVisible);

        screen.MoveSelection(-1);
        screen.Activate();
        screen.TickRest();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void EscapeDoesNotAnswerTheStopPrompt()
    {
        // menucore.pas:748-750: only Y or N ends the Yes/No menu.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');

        screen.Cancel();
        screen.TickRest();
        Assert.Equal(CampScreenMode.RestStopConfirm, screen.Mode);
        screen.Cancel();
        screen.Type(' ');

        Assert.Equal(CampScreenMode.RestStopConfirm, screen.Mode);
        Assert.Equal(1, screen.Selection);
    }

    [Fact]
    public void KeyPressedDuringAMessageIsSeenBeforeTheNextStep()
    {
        // gametime.pas:522: input is only checked at the top of the
        // loop, after the message pause has ended.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        cleric.Spells.SetMemorized(1, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');
        for (var step = 1; step <= 51; step++)
        {
            screen.TickRest();
        }
        Assert.NotNull(screen.RestMessage);

        screen.Type('y');
        Assert.NotNull(screen.RestMessage);
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        screen.AdvanceRestMessage();
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        screen.TickRest();

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.True(cleric.Spells.Memorized[1]!.Pending);
    }

    [Fact]
    public void InterruptedRestShowsItsMessageAndLeavesCamp()
    {
        // gametime.pas:539-552 and camp.pas:1150: an interruption ends
        // the camp menu loop after the message pause.
        var (screen, camp, cleric) = CreateRestScreen();
        camp.GetOrCreateKrynnWorld().SetRestInterruption(1, 100);
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        OpenRestMenu(screen);
        screen.Type('R');

        screen.TickRest();

        Assert.Equal(
            new CampRestMessage(
                CampRestMessageKind.Interrupted,
                "Your repose is suddenly interrupted!"),
            screen.RestMessage);
        Assert.Equal("00:04:10", screen.RestTime);
        Assert.False(screen.RestInterrupted);

        screen.AdvanceRestMessage();

        Assert.True(screen.RestInterrupted);
        Assert.True(screen.ExitRequested);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void WholePartyHealMessageAppearsAfterADayOfRest()
    {
        // gametime.pas:337-357.
        var (screen, _, cleric) = CreateRestScreen();
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 4;
        OpenRestMenu(screen);
        screen.Type('d');
        screen.Type('a');
        Assert.Equal("01:00:00", screen.RestTime);
        screen.Type('r');

        for (var step = 1; step <= 287; step++)
        {
            screen.TickRest();
            Assert.Null(screen.RestMessage);
        }
        screen.TickRest();

        Assert.Equal(
            new CampRestMessage(
                CampRestMessageKind.PartyHealed,
                "The Whole Party Is Healed"),
            screen.RestMessage);
        Assert.Equal(5, cleric.CurrentHitPoints);
        screen.AdvanceRestMessage();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void TwoDayRestExposesUpdatedMoonPhase()
    {
        var (screen, camp, _) = CreateRestScreen();
        var world = camp.GetOrCreateKrynnWorld();
        OpenRestMenu(screen);
        screen.Type('d');
        screen.Type('a');
        screen.Type('a');
        screen.Type('r');

        for (var step = 0;
             step < 576;
             step++)
        {
            screen.TickRest();
            screen.AdvanceRestMessage();
        }

        Assert.Equal(2, camp.Clock[GameClockUnit.Day]);
        Assert.Equal(
            (2, 3, 2, 2, 0, 2),
            (
                screen.TopJunctions.First,
                screen.TopJunctions.Second,
                screen.TopJunctions.Third,
                (int)world.Zone0[0x3F8],
                (int)world.Zone0[0x3FA],
                (int)world.Zone0[0x3FC]));
        Assert.Equal((2, 3, 2), (
            world.TopJunction(0),
            world.TopJunction(1),
            world.TopJunction(2)));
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

    private static void OpenRestMenu(CampScreenSession screen)
    {
        screen.MoveSelection(3);
        screen.Activate();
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
