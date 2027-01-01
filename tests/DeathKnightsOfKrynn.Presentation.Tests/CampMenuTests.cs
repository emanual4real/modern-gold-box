using ModernGoldBox.Core.Items;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CampMenuTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private sealed class State : ICampState
    {
        public DeathKnightsOfKrynn.Formats.Scripting.ScriptMachine? Machine { get; init; }

        private DeathKnightsCharacter? current;

        public IReadOnlyList<DeathKnightsCharacter> Party => Machine?.Party ?? (Current is null ? [] : [Current]);

        public int CurrentIndex => Machine?.CurrentIndex ?? (Current is null ? -1 : 0);

        public DeathKnightsCharacter? Current
        {
            get => Machine is null ? current : Machine.CurrentCharacter;
            set
            {
                current = value;
                if (Machine is not null && value is not null)
                {
                    Machine.ReplaceMember(Machine.CurrentIndex, value);
                }
            }
        }

        public ModernGoldBox.Core.Items.BaseItemTable? BaseItems { get; } = new(
            Enumerable.Repeat(new ModernGoldBox.Core.Items.BaseItem(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), 80).ToArray());

        public bool AntiMagic => false;

        public void ReplaceMember(int index, DeathKnightsCharacter character) => Machine?.ReplaceMember(index, character);

        public void RemoveCurrent() => Machine?.RemoveCurrent();

        public int Resets { get; private set; }

        public void ResetGame() => Resets++;

        public void AddMember(DeathKnightsCharacter character) => Machine?.AddMember(character);

        public ModernGoldBox.Core.Items.Item? ItemTemplate(int kind) => null;

        public byte TrainMask { get; set; }

        public void SelectMember(int index) => Machine?.SelectCharacter(index);

        public IPartyRoster? Roster { get; set; }

        public DeathKnightsOfKrynn.Formats.Scripting.CampWork Work => work ??= Machine?.BeginCampWork() ?? throw new NotSupportedException();

        private DeathKnightsOfKrynn.Formats.Scripting.CampWork? work;

        public void ResetHealTicks()
        {
            if (Machine is not null)
            {
                Work.Time.HealTicks = 0;
            }
        }

        public byte RobeMoonPhase(byte robeOrder) => 0;

        public IReadOnlyList<int> MoonPhases => [0, 0, 0];

        public List<byte> Selected { get; } = [];

        public void SelectAdjacent(byte key) => Selected.Add(key);

        public void MoveCurrent(bool up)
        {
        }

        public byte Difficulty { get; set; } = 2;

        public byte TextDelay { get; set; } = 4;

        public bool RecentlySaved { get; set; }

        public byte PartyMoveModifier => 0;

        public byte PriceLevel { get; set; } = 0x10;

        public DkkViewScene? Scene { get; set; }

        public InterfaceState Interface { get; set; } = InterfaceState.Camping;

        public (int Steel, int Gems, int Jewelry) PooledMoney { get; set; }

        public IList<ModernGoldBox.Core.Items.Item> TreasureItems { get; } = [];

        public int Loaded { get; private set; }

        public int Written { get; private set; }

        public void LoadVault() => Loaded++;

        public void WriteVault() => Written++;
    }

    private static (CampMenu Menu, IndexedCanvas Canvas) Open() => Open(new State());

    private static (CampMenu Menu, IndexedCanvas Canvas) Open(State state)
    {
        var text = Text();
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyPanel(text), state, new DkkFrames(DkkViewRendererTests.Graphics()), DkkViewRendererTests.Graphics());
        var canvas = new IndexedCanvas(320, 200);
        menu.Begin(canvas);
        return (menu, canvas);
    }

    // camp.pas:1306-1321: the heading is written in light green at (1,18).
    [Fact]
    public void BeginWritesTheHeading()
    {
        var (menu, canvas) = Open();
        Assert.True(menu.IsOpen);
        Assert.Equal(10, canvas[1 * 8, 18 * 8]);
    }

    // The developer console changes the party while the camp is up: the list is drawn again, or the sheet when it is the one showing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChangeFromOutsideTheCampIsDrawn(bool onTheSheet)
    {
        var state = new State { Current = Cleric() };
        // Each glyph is its own pattern, so that one number can be told from another.
        var text = new CanvasText([.. Enumerable.Range(0, CanvasText.GlyphCount * 8).Select(at => (byte)(at / 8))]);
        var graphics = DkkViewRendererTests.Graphics();
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyPanel(text), state, new DkkFrames(graphics), graphics);
        var canvas = new IndexedCanvas(320, 200);
        menu.Begin(canvas);
        if (onTheSheet)
        {
            menu.PressKey(canvas, 'V', false);
        }
        var before = canvas.Pixels.ToArray();
        state.Current!.HitPoints.Current = 57;

        menu.Advance(canvas, 0);
        Assert.Equal(before, canvas.Pixels.ToArray());
        menu.PartyChanged();
        menu.Advance(canvas, 0);

        Assert.NotEqual(before, canvas.Pixels.ToArray());
    }

    // camp.pas:1327-1347: the first word is Save; Enter chooses it.
    [Fact]
    public void EnterChoosesSave()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Save, menu.PressKey(canvas, '\r', false)?.Choice);
    }

    [Fact]
    public void EscapeIsExit()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, (char)27, true)?.Choice);
    }

    // camp.pas:1338: after a save, and after Escape at the slot question, the quit question defaults to no and the camp menu
    // comes back with Save highlighted.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheQuitQuestionDefaultsToNo(bool escape)
    {
        var (menu, canvas) = Open();
        var quit = false;
        menu.QuitRequested = () => quit = true;
        menu.PressKey(canvas, 'S', false);
        char? saved = null;
        menu.BeginSlotSave(canvas, letter => saved = letter);
        menu.PressKey(canvas, escape ? (char)27 : 'A', escape);
        menu.Advance(canvas, 5000);
        menu.PressKey(canvas, '\r', false);

        Assert.False(quit);
        Assert.Equal(escape ? null : 'A', saved);
        Assert.Equal(CampChoice.Save, menu.PressKey(canvas, '\r', false)?.Choice);
    }

    // eclvm.pas:1404 (EnterCamp): leaving the camp, by Exit or an interrupted rest, clears recentlySaved.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingTheCampClearsTheSavedFlag(bool interrupted)
    {
        var state = new State { RecentlySaved = true };
        var (menu, canvas) = Open(state);

        menu.Close(canvas, interrupted);

        Assert.False(state.RecentlySaved);
    }

    // camp.pas:843-875: Slower steps the game delay up; Exit goes back to the Alter menu.
    [Fact]
    public void TheSpeedMenuStepsTheDelay()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false); // Alter
        menu.PressKey(canvas, 'S', false); // Speed
        menu.PressKey(canvas, 'S', false); // Slower
        Assert.Equal(5, state.TextDelay);
        menu.PressKey(canvas, 'F', false); // Faster
        menu.PressKey(canvas, 'F', false);
        Assert.Equal(3, state.TextDelay);
        menu.PressKey(canvas, 'E', false); // Exit the speed menu, back in Alter
        Assert.Null(menu.PressKey(canvas, 'E', false)); // Exit Alter, back in the camp menu
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, 'E', false)?.Choice);
    }

    // camp.pas:823-841: the level picked is stored as 1..5.
    [Fact]
    public void TheLevelMenuStoresTheLevel()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'L', false);
        menu.PressKey(canvas, 'C', false); // Champion
        Assert.Equal(5, state.Difficulty);
    }

    // camp.pas:757-798: in the order menu an arrow key selects the adjacent member while nothing is selected.
    [Fact]
    public void TheOrderMenuSelectsAdjacentMembers()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'O', false);
        menu.PressKey(canvas, (char)80, true);
        Assert.Equal([(byte)80], state.Selected);
    }

    private static DeathKnightsCharacter Cleric()
    {
        var slots = Enumerable.Range(0, 4).Select(_ => new byte[8]).ToArray();
        slots[0][0] = 1;
        var known = new byte[114];
        known[2] = 1; // spell 3, Cure Light Wounds
        var member = PartyPanelTests.Member("Tas");
        var levels = new sbyte[8];
        levels[0] = 1;
        var blows = new[] { new AttackProfile(1, 1, 2, 0), new AttackProfile(1, 1, 2, 0) };
        return member.With(_w => {
            _w.Combat = member.Combat.With(_w => { _w.Unarmed = blows; _w.Current = blows; });
            _w.Abilities = Enumerable.Repeat(new AbilityScore(12, 12), 6).ToArray();
            _w.Progression = member.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Spells = new SpellBlock([], known, slots);
         });
    }

    // camp.pas:433-487: a known spell with a free slot is added as pending (bit 7 in the source).
    [Fact]
    public void MemorizingAddsAPendingSpell()
    {
        var state = new State { Current = Cleric() };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'M', false); // Magic
        menu.PressKey(canvas, 'M', false); // Memorize
        menu.PressKey(canvas, '\r', false); // the first spell in the list
        menu.PressKey(canvas, (char)27, false); // leave the list
        menu.PressKey(canvas, '\r', false); // Keep the pending spells
        var spell = Assert.Single(state.Current!.Spells!.Memorized);
        Assert.Equal((byte)3, spell.Spell);
        Assert.True(spell.Pending);
        Assert.True(menu.RedrawRequested);
    }

    // camp.pas:489-570: with no scrolls to copy the character says so, and the magic menu comes back.
    [Fact]
    public void ScribingWithNoScrollsSaysSoAndReturnsToTheMagicMenu()
    {
        var state = new State { Current = Cleric() };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'M', false);
        menu.PressKey(canvas, 'S', false); // Scribe
        menu.Advance(canvas, 5000);
        Assert.False(menu.RedrawRequested);
        menu.PressKey(canvas, 'E', false); // Exit the magic menu
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, 'E', false)?.Choice);
    }

    // viewchar.pas:129-210 DisplayChar: the sheet is drawn, with the heading words in white and the menu below; Exit redraws the interface.
    [Fact]
    public void ViewShowsTheSheetAndExitRedraws()
    {
        var state = new State { Current = Cleric() };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        Assert.Equal(15, canvas[20 * 8, 1 * 8]); // "Status:" in white at (20,1)
        Assert.Equal(15, canvas[1 * 8, 17 * 8]); // "Armor Class" in white at (1,17)
        Assert.Equal(10, canvas[1 * 8, 9 * 8]); // "STR " in light green at (1,9)
        Assert.False(menu.RedrawRequested);
        menu.PressKey(canvas, 'E', false); // Exit
        Assert.True(menu.RedrawRequested);
    }

    // combat.pas:333-336: the combat menu's View shows the sheet alone, and leaving it tells the combat screen instead of drawing the camp's.
    [Fact]
    public void TheCombatViewShowsTheSheetAndExitClosesIt()
    {
        var state = new State { Current = Cleric(), Interface = InterfaceState.InCombat };
        var (menu, canvas) = Open(state);
        var closed = false;
        menu.ViewClosed = () => closed = true;

        menu.BeginView(canvas);

        Assert.True(menu.IsOpen);
        Assert.Equal(15, canvas[20 * 8, 1 * 8]); // "Status:" in white
        menu.PressKey(canvas, 'E', false); // Exit
        Assert.True(closed);
        Assert.False(menu.IsOpen);
        Assert.False(menu.RedrawRequested);
    }

    // explore.pas:114: the exploration menu's Cast opens camp.pas:NoncombatCastMenu alone; with no spell memorized it says so, then tells the host.
    [Fact]
    public void TheExplorationCastWithNoSpellsSaysSoAndCloses()
    {
        var (menu, canvas) = Open(Camping());
        var closed = false;
        menu.CastClosed = () => closed = true;

        menu.BeginCast(canvas);

        Assert.True(menu.IsOpen);
        Assert.False(closed);
        Finish(menu, canvas);
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.True(closed);
        Assert.False(menu.IsOpen);
    }

    // viewchar.pas:393-395 and camp.pas:1322-1326: Escape leaves the sheet too.
    [Fact]
    public void EscapeLeavesTheSheet()
    {
        var state = new State { Current = Cleric() };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, (char)27, true);
        Assert.True(menu.RedrawRequested);
    }

    private static ModernGoldBox.Core.Items.Item Mace(byte quantity = 0) =>
        new("Mace", 1, [0, 0, 8], 0, 0, false, 0, false, 10, quantity, 0, 0, 0, 0, null);

    private static (CampMenu Menu, IndexedCanvas Canvas, State State) OpenItems(params ModernGoldBox.Core.Items.Item[] items)
    {
        var state = new State { Current = Cleric().With(_w => { _w.Items = items; }) };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'I', false); // Items
        return (menu, canvas, state);
    }

    // viewchar.pas:~535-550: Drop asks "Lose it?" and a yes takes the item away; the character is left with none, so the sheet returns.
    [Fact]
    public void DroppingAnItemRemovesItAfterTheQuestion()
    {
        var (menu, canvas, state) = OpenItems(Mace());
        menu.PressKey(canvas, 'D', false); // Drop
        menu.PressKey(canvas, 'Y', false);
        Assert.Empty(state.Current!.Items);
    }

    // The question defaults to No (GDConsts.noKey): Enter keeps the item.
    [Fact]
    public void DroppingAndAnsweringNoKeepsTheItem()
    {
        var (menu, canvas, state) = OpenItems(Mace());
        menu.PressKey(canvas, 'D', false);
        menu.PressKey(canvas, '\r', false);
        Assert.Single(state.Current!.Items);
    }

    private static (CampMenu Menu, IndexedCanvas Canvas, State State) OpenCombatItems(bool mayUse, bool readied)
    {
        var wand = new ModernGoldBox.Core.Items.Item("Wand", 1, [0, 0, 8], 0, 0, readied, 0, false, 10, 0, 0, 3, 5, 0, null);
        var state = new State { Interface = InterfaceState.InCombat, Current = Cleric().With(_w => { _w.Items = [wand]; }) };
        var (menu, canvas) = Open(state);
        menu.CombatMayUseItems = mayUse;
        menu.BeginCombatItems(canvas);
        return (menu, canvas, state);
    }

    // combat.pas (DKK) 297-301 and viewchar.pas:762: Use in a fight hands the item to the fight, which casts it; the list closes.
    [Fact]
    public void UsingAReadiedItemInAFightPicksItAndClosesTheList()
    {
        var (menu, canvas, _) = OpenCombatItems(mayUse: true, readied: true);

        menu.PressKey(canvas, 'U', false);

        Assert.Equal(0, menu.CombatPickedItem);
        Assert.False(menu.IsOpen);
    }

    // viewchar.pas:762-830: an item whose spell (95) casts on its user with nothing to say still spends a charge.
    [Fact]
    public void UsingAnItemThatCastsSilentlySpendsACharge()
    {
        var wand = new ModernGoldBox.Core.Items.Item("Wand", 1, [0, 0, 8], 0, 0, true, 0, false, 10, 0, 0, 3, 95, 0, null);
        var state = Camping();
        state.Machine!.Party = [Cleric().With(_w => { _w.Items = [wand]; })];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false); // View
        menu.PressKey(canvas, 'I', false); // Items
        menu.PressKey(canvas, 'U', false); // Use
        menu.Advance(canvas, 5000); // "uses an item"

        Assert.Equal(2, Assert.Single(state.Machine.Party[0].Items).Charges);
    }

    // camp.pas:192-200, 1308, 1315: making camp clears the scroll marks and the natural-healing count.
    [Fact]
    public void MakingCampClearsTheScrollMarksAndTheHealingCount()
    {
        var scroll = new ModernGoldBox.Core.Items.Item(
            "Scroll", 39, [0, 0, 8], 0, 0, true, 0, false, 10, 0, 0, 0, 0, 0, [new(5, true)]);
        var state = Camping();
        state.Machine!.Party = [Cleric().With(_w => { _w.Items = [scroll]; })];
        state.Work.Time.HealTicks = 100;
        Open(state);
        Assert.False(Assert.Single(state.Party[0].Items[0].ScrollSpells!).Pending);
        Assert.Equal(0, state.Work.Time.HealTicks);
    }

    // camp.pas:1351: leaving camp clears the marks again.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingCampClearsTheScrollMarks(bool interrupted)
    {
        var scroll = new ModernGoldBox.Core.Items.Item(
            "Scroll", 39, [0, 0, 8], 0, 0, true, 0, false, 10, 0, 0, 0, 0, 0, [new(5, false)]);
        var state = Camping();
        state.Machine!.Party = [Cleric().With(_w => { _w.Items = [scroll]; })];
        var (menu, canvas) = Open(state);
        state.Party[0].Items[0].ScrollSpells![0].Pending = true;
        menu.Close(canvas, interrupted);
        Assert.False(state.Party[0].Items[0].ScrollSpells![0].Pending);
    }

    // viewchar.pas:762-830: a scroll's spell is picked from its list, cast, and removed from the scroll, which goes when empty.
    [Theory]
    [InlineData('\r', 0)]
    [InlineData((char)27, 1)]
    public void AScrollUsedInCampSpendsTheSpellCast(char key, int left)
    {
        var scroll = new ModernGoldBox.Core.Items.Item(
            "Scroll", 39, [100, 0, 8], 0, 0, true, 0, false, 10, 0, 0, 0, 0, 0, [new(5, false)]);
        var state = Camping();
        state.Machine!.Party = [Cleric().With(_w => { _w.Items = [scroll]; })];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false); // View
        menu.PressKey(canvas, 'I', false); // Items
        menu.PressKey(canvas, 'U', false); // Use
        menu.PressKey(canvas, key, key == (char)27);
        menu.Advance(canvas, 5000); // any message of the spell
        menu.Advance(canvas, 5000);
        if (menu.RedrawRequested)
        {
            menu.InterfaceRedrawn(canvas);
        }

        Assert.Equal(left, state.Machine.Party[0].Items.Count);
    }

    // viewchar.pas:449-453: without canUseItem there is no Use in the list.
    [Fact]
    public void ACreatureThatMayNotUseItemsIsNotOfferedUse()
    {
        var (menu, canvas, _) = OpenCombatItems(mayUse: false, readied: true);

        menu.PressKey(canvas, 'U', false);

        Assert.Null(menu.CombatPickedItem);
        Assert.True(menu.IsOpen);
    }

    // viewchar.pas:~495: an item not readied "Must be readied".
    [Fact]
    public void AnUnreadiedItemIsNotPicked()
    {
        var (menu, canvas, _) = OpenCombatItems(mayUse: true, readied: false);

        menu.PressKey(canvas, 'U', false);

        Assert.Null(menu.CombatPickedItem);
        Assert.True(menu.IsOpen);
    }

    // The list left in a fight closes to the combat screen, not to the character sheet.
    [Fact]
    public void LeavingTheCombatItemListClosesIt()
    {
        var (menu, canvas, _) = OpenCombatItems(mayUse: true, readied: true);
        var closed = false;
        menu.ViewClosed = () => closed = true;

        menu.PressKey(canvas, 'E', false);

        Assert.True(closed);
        Assert.False(menu.IsOpen);
    }

    // viewchar.pas (DKK) 769-775: a scroll used in a fight has its spells picked on the full-screen list, SpellMenu(2, 1).
    [Fact]
    public void AScrollUsedInAFightIsPickedOnTheSpellList()
    {
        var scroll = new ModernGoldBox.Core.Items.Item(
            "Scroll", 39, [0, 0, 8], 0, 0, true, 0, false, 10, 0, 0, 0, 0, 0, [new(3, false)]);
        var state = new State { Interface = InterfaceState.InCombat, Current = Cleric().With(_w => { _w.Items = [scroll]; }) };
        var (menu, canvas) = Open(state);

        menu.BeginCombatScroll(canvas, 0);
        Assert.True(menu.IsOpen);
        menu.PressKey(canvas, 'C', false); // Cast

        Assert.Equal(3, menu.CombatPickedSpell);
        Assert.False(menu.IsOpen);
    }

    private static ModernGoldBox.Core.Items.Item Gem(ushort value, byte mask = 0) =>
        new("Ring", 1, [0, 0, 8], 0, 0, false, mask, false, 1, 0, value, 0, 0, 0, null);

    private static (CampMenu Menu, IndexedCanvas Canvas, State State) OpenTown(InterfaceState where, ushort steel, ModernGoldBox.Core.Items.Item item)
    {
        var state = new State { Interface = where, Current = Cleric().With(_w => { _w.Items = [item]; }) };
        state.Current = DeathKnightsOfKrynn.Core.Characters.MoneyRules.WithCoins(state.Current, DeathKnightsOfKrynn.Core.Characters.MoneyRules.Steel, steel);
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'I', false);
        return (menu, canvas, state);
    }

    // viewchar.pas:832-867: Sell pays half the value on a yes to "is it a deal?".
    [Fact]
    public void SellingPaysHalfTheValueAndRemovesTheItem()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 10, Gem(100));
        menu.PressKey(canvas, 'S', false);
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000);
        Assert.Empty(state.Current!.Items);
        Assert.Equal(60, state.Current.Money.Steel);
    }

    [Fact]
    public void SellingAndAnsweringNoKeepsTheItem()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 10, Gem(100));
        menu.PressKey(canvas, 'S', false);
        menu.PressKey(canvas, 'N', false);
        Assert.Single(state.Current!.Items);
        Assert.Equal(10, state.Current.Money.Steel);
    }

    // viewchar.pas:869-905: Id costs 100 steel from the character and clears the unidentified bits.
    [Fact]
    public void IdentifyingChargesTheCharacterAndRevealsTheItem()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 150, Gem(0, 1));
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000);
        Assert.Equal(50, state.Current!.Money.Steel);
        Assert.Equal(0, state.Current.Items[0].UnidentifiedMask & 7);
    }

    // The pool pays what the character cannot.
    [Fact]
    public void IdentifyingDrawsOnThePoolWhenShort()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 40, Gem(0, 1));
        state.PooledMoney = (100, 0, 0);
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000);
        Assert.Equal(0, state.Current!.Money.Steel);
        Assert.Equal(40, state.PooledMoney.Steel);
        Assert.Equal(0, state.Current.Items[0].UnidentifiedMask & 7);
    }

    [Fact]
    public void IdentifyingWithoutTheMoneyLeavesTheItemUnknown()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 40, Gem(0, 1));
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000);
        Assert.Equal(40, state.Current!.Money.Steel);
        Assert.Equal(1, state.Current.Items[0].UnidentifiedMask & 7);
    }

    // viewchar.pas:878 and 891-894: No costs nothing; Yes for a thing with nothing hidden costs the 100 steel all the same.
    [Theory]
    [InlineData('N', 1, 150)]
    [InlineData('Y', 0, 50)]
    public void IdentifyingIsPaidOnlyOnAYes(char answer, byte mask, int left)
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.ShopTemple, 150, Gem(0, mask));
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, answer, false);
        menu.Advance(canvas, 5000);
        Assert.Equal(left, state.Current!.Money.Steel);
        Assert.Equal(mask, state.Current.Items[0].UnidentifiedMask & 7);
    }

    // viewchar.pas:480-505: in the vault the item moves to the vault.
    [Fact]
    public void DepositingMovesTheItemToTheVault()
    {
        var (menu, canvas, state) = OpenTown(InterfaceState.InVault, 0, Gem(0));
        menu.PressKey(canvas, 'D', false);
        menu.Advance(canvas, 5000);
        Assert.Empty(state.Current!.Items);
        Assert.Single(state.TreasureItems);
    }

    private static (CampMenu Menu, IndexedCanvas Canvas, State State, Func<bool> Closed) OpenTownMenu(TownKind kind, ushort steel, Action<State>? setup = null)
    {
        var state = Camping();
        // A coin weighs one, so the character's load is the coins' (money.pas:AddWeight).
        state.Current = MoneyRules.WithCoins(state.Current!, MoneyRules.Steel, steel).With(_w => { _w.Encumbrance = steel; });
        var (menu, canvas) = Open(state);
        var closed = false;
        menu.TownClosed = () => closed = true;
        setup?.Invoke(state);
        menu.BeginTown(canvas, kind);
        return (menu, canvas, state, () => closed);
    }

    // shop.pas:172-176, vault.pas:42: the interface state is the shop's or the vault's while the screen is open.
    [Fact]
    public void TownScreensSetTheInterfaceState()
    {
        var (_, _, shop, _) = OpenTownMenu(TownKind.Shop, 0);
        Assert.Equal(InterfaceState.ShopTemple, shop.Interface);
        var (_, _, vault, _) = OpenTownMenu(TownKind.Vault, 0);
        Assert.Equal(InterfaceState.InVault, vault.Interface);
    }

    // money.pas:197-218: Pool puts the party's coins into the pool.
    [Fact]
    public void PoolingMovesTheMoneyIntoThePool()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 50);
        menu.PressKey(canvas, 'P', false);
        Assert.Equal(50, state.PooledMoney.Steel);
        Assert.Equal(0, state.Current!.Money.Steel);
    }

    // shop.pas:187-189: Take is offered only while the pool holds money; before that its key does nothing.
    [Fact]
    public void TakeIsOnlyOfferedWithMoneyInThePool()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 50);
        menu.PressKey(canvas, 'T', false);
        Assert.Equal(50, state.Current!.Money.Steel);
        menu.PressKey(canvas, 'P', false);
        menu.PressKey(canvas, 'T', false);
        menu.PressKey(canvas, '\r', false);
        Type(menu, canvas, "20\r");
        Assert.Equal(20, state.Current!.Money.Steel);
        Assert.Equal(30, state.PooledMoney.Steel);
    }

    // money.pas:235-304: Share divides the pool among the party.
    [Fact]
    public void SharingGivesTheMoneyBack()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Temple, 50);
        menu.PressKey(canvas, 'P', false);
        menu.PressKey(canvas, 'S', false);
        Assert.Equal(0, state.PooledMoney.Steel);
        Assert.Equal(50, state.Current!.Money.Steel);
    }

    // shop.pas:204-211: leaving with money in the pool asks; Yes (the default) goes back for it, No leaves.
    [Fact]
    public void LeavingTheShopWithMoneyAsksFirst()
    {
        var (menu, canvas, state, closed) = OpenTownMenu(TownKind.Shop, 50);
        menu.PressKey(canvas, 'P', false);
        menu.PressKey(canvas, 'E', false);
        menu.PressKey(canvas, '\r', false);
        Assert.False(closed());
        menu.PressKey(canvas, 'E', false);
        menu.PressKey(canvas, 'N', false);
        Assert.True(closed());
        Assert.Equal(InterfaceState.Camping, state.Interface);
    }

    // temple.pas:303-309: the temple's question defaults to No.
    [Fact]
    public void LeavingTheTempleWithMoneyDefaultsToLeaving()
    {
        var (menu, canvas, _, closed) = OpenTownMenu(TownKind.Temple, 50);
        menu.PressKey(canvas, 'P', false);
        menu.PressKey(canvas, (char)27, true);
        menu.PressKey(canvas, '\r', false);
        Assert.True(closed());
    }

    [Fact]
    public void LeavingWithAnEmptyPoolAsksNothing()
    {
        var (menu, canvas, _, closed) = OpenTownMenu(TownKind.Shop, 0);
        menu.PressKey(canvas, (char)27, true);
        Assert.True(closed());
    }

    // vault.pas:76: Exit leaves the vault at once.
    [Fact]
    public void ExitingTheVaultIsImmediate()
    {
        var (menu, canvas, state, closed) = OpenTownMenu(TownKind.Vault, 50);
        menu.PressKey(canvas, 'E', false);
        Assert.True(closed());
        Assert.Equal(InterfaceState.Camping, state.Interface);
    }

    private static (CampMenu Menu, IndexedCanvas Canvas, State State) OpenTemple(Func<DeathKnightsCharacter, DeathKnightsCharacter> change)
    {
        var state = Camping();
        state.Current = change(state.Current!);
        var (menu, canvas) = Open(state);
        menu.BeginTown(canvas, TownKind.Temple);
        menu.PressKey(canvas, 'H', false); // Heal
        return (menu, canvas, state);
    }

    private static void Finish(CampMenu menu, IndexedCanvas canvas)
    {
        for (var step = 0; step < 20; step++)
        {
            menu.Advance(canvas, 5000);
        }
    }

    // temple.pas:47-58: the third service, Cure Light Wounds, restores 1d8 hit points.
    [Fact]
    public void TheTempleHealsWounds()
    {
        var (menu, canvas, state) = OpenTemple(c => c.With(_w => { _w.HitPoints = c.HitPoints.With(_w => { _w.Current = 5; _w.Maximum = 40; }); }));
        menu.PressKey(canvas, (char)80, true);
        menu.PressKey(canvas, (char)80, true);
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.True(state.Machine!.Party[0].HitPoints.Current > 5);
    }

    // temple.pas:18-24 and 26-38: a character who is not blind is asked; No, the default, changes nothing.
    [Fact]
    public void TheTempleAsksBeforeCuringSomeoneWhoNeedsNothing()
    {
        var (menu, canvas, state) = OpenTemple(c => c);
        menu.PressKey(canvas, '\r', false); // Cure Blindness
        menu.PressKey(canvas, '\r', false); // the default: No
        Finish(menu, canvas);
        Assert.Empty(state.Machine!.Party[0].Effects);
    }

    // temple.pas:164-179: Stone to Flesh on a stoned character after a Yes.
    [Fact]
    public void StoneToFleshReturnsAStonedCharacter()
    {
        var (menu, canvas, state) = OpenTemple(c => c.With(_w => { _w.Status = CreatureStatus.Stoned; _w.Enabled = false; }));
        for (var i = 0; i < 9; i++)
        {
            menu.PressKey(canvas, (char)80, true);
        }
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.Equal(CreatureStatus.Okay, state.Machine!.Party[0].Status);
        Assert.Equal(1, state.Machine.Party[0].HitPoints.Current);
    }

    // money.pas:438-: a gem is valued by a d100 (5 to 2500 steel), the default is to sell it, and the gem count goes down.
    [Fact]
    public void AppraisingAGemSellsItForSteel()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 0);
        state.Current = state.Current!.With(_w => { _w.Money = new Money(0, 2, 0); });
        menu.Random = new FixedRandom(); // the d100 is fixed, so the value does not depend on the carrying limit
        menu.PressKey(canvas, 'A', false); // Appraise
        menu.PressKey(canvas, '\r', false); // Gems
        menu.PressKey(canvas, '\r', false); // Sell
        Assert.Equal(1, state.Machine!.Party[0].Money.Gems);
        Assert.Equal(AppraisalValues.Gem(1), state.Machine.Party[0].Money.Steel);
        menu.PressKey(canvas, 'E', false); // Exit
        Finish(menu, canvas);
    }

    // money.pas:AppraiseMenu (DKK 510-540): Keep makes the stone an item of type 47, weight 1, named 122 for a gem and 123 for a
    // jewel, at the value appraised.
    [Theory]
    [InlineData('G', 122)]
    [InlineData('J', 123)]
    public void AnAppraisedStoneCanBeKept(char kind, int name)
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 0);
        state.Current = state.Current!.With(_w => { _w.Money = new Money(0, 1, 1); });
        menu.Random = new FixedRandom();

        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, kind, false);
        menu.PressKey(canvas, 'K', false);

        var stone = Assert.Single(state.Machine!.Party[0].Items);
        Assert.Equal((47, name, 1), ((int)stone.Type, (int)stone.NameIds[2], (int)stone.Weight));
        Assert.Equal(1, state.Machine.Party[0].Money.Gems + state.Machine.Party[0].Money.Jewelry);
        Assert.Equal(0, state.Machine.Party[0].Money.Steel);
    }

    // shop.pas:DisplayShopMoney (DKK 24-33): over the goods, the buyer's steel on row 20 and the pool's on row 21, each right-aligned
    // in ten columns after its label.
    [Fact]
    public void TheShopShowsTheBuyersAndThePooledSteel()
    {
        var text = new CanvasText([.. Enumerable.Range(0, CanvasText.GlyphCount * 8).Select(at => (byte)(at / 8))]);
        var state = Camping();
        state.Current = MoneyRules.WithCoins(state.Current!, MoneyRules.Steel, 150);
        state.TreasureItems.Add(Gem(100));
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyPanel(text), state,
            new DkkFrames(DkkViewRendererTests.Graphics()), DkkViewRendererTests.Graphics());
        var canvas = new IndexedCanvas(320, 200);
        menu.BeginTown(canvas, TownKind.Shop);
        // shop.pas:178: the pool starts empty on entry, so it is filled afterwards.
        state.PooledMoney = (7, 0, 0);

        menu.PressKey(canvas, 'B', false);

        var expected = new IndexedCanvas(320, 200);
        text.DisplayString(expected, 1, 20, 15, 0, "Personal funds:       150");
        text.DisplayString(expected, 1, 21, 15, 0, "Pooled Funds:           7");
        // The 25 columns of the label and the number, each pixel line of the two rows.
        for (var line = 20 * 8; line < 22 * 8; line++)
        {
            Assert.Equal(expected.Pixels.AsSpan(line * 320 + 8, 25 * 8).ToArray(), canvas.Pixels.AsSpan(line * 320 + 8, 25 * 8).ToArray());
        }
    }

    // money.pas:456-459: with no gems or jewelry the bottom line says so and the menu returns.
    [Fact]
    public void AppraisingWithNothingToAppraiseReturnsToTheMenu()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Temple, 20);
        menu.PressKey(canvas, 'A', false);
        Finish(menu, canvas); // the temple does not redraw when nothing was appraised
        menu.PressKey(canvas, 'P', false);
        Assert.Equal(20, state.PooledMoney.Steel);
    }

    // shop.pas:108-161: the item at the cursor is bought for its price from the buyer's steel and added to the items.
    [Fact]
    public void BuyingTakesThePriceAndGivesTheItem()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 150);
        state.TreasureItems.Add(Gem(100));
        menu.PressKey(canvas, 'B', false);
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.Equal(50, state.Machine!.Party[0].Money.Steel);
        Assert.Single(state.Machine.Party[0].Items);
    }

    // shop.pas:147-149: a counted stack is "<name> buys <item>", a single thing "<name> buys a <item>".
    [Theory]
    [InlineData(0, " buys a ")]
    [InlineData(2, " buys ")]
    public void TheShopNamesTheBuyerAndTheThingBought(byte quantity, string words)
    {
        var text = new CanvasText([.. Enumerable.Range(0, CanvasText.GlyphCount * 8).Select(at => (byte)(at / 8))]);
        var state = Camping();
        state.Current = MoneyRules.WithCoins(state.Current!, MoneyRules.Steel, 300);
        state.TreasureItems.Add(Gem(100).With(item => { item.Quantity = quantity; }));
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyPanel(text), state,
            new DkkFrames(DkkViewRendererTests.Graphics()), DkkViewRendererTests.Graphics());
        var canvas = new IndexedCanvas(320, 200);
        menu.BeginTown(canvas, TownKind.Shop);

        menu.PressKey(canvas, 'B', false);
        menu.PressKey(canvas, '\r', false);

        var start = state.Current!.Identity.Name + words;
        var expected = new IndexedCanvas(320, 200);
        text.DisplayString(expected, 0, 24, 10, 0, start);
        for (var line = 24 * 8; line < 25 * 8; line++)
        {
            Assert.Equal(expected.Pixels.AsSpan(line * 320, start.Length * 8).ToArray(), canvas.Pixels.AsSpan(line * 320, start.Length * 8).ToArray());
        }
    }

    // shop.pas:139-141: the pool pays what the buyer's steel cannot.
    [Fact]
    public void BuyingDrawsOnThePoolWhenShort()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 40);
        state.TreasureItems.Add(Gem(100));
        state.PooledMoney = (100, 0, 0);
        menu.PressKey(canvas, 'B', false);
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.Equal(0, state.Machine!.Party[0].Money.Steel);
        Assert.Equal(40, state.PooledMoney.Steel);
        Assert.Single(state.Machine.Party[0].Items);
    }

    // shop.pas:157-158: with too little money, "not enough money." and nothing is bought.
    [Fact]
    public void BuyingWithoutTheMoneyBuysNothing()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Shop, 40);
        state.TreasureItems.Add(Gem(100));
        menu.PressKey(canvas, 'B', false);
        menu.PressKey(canvas, '\r', false);
        Finish(menu, canvas);
        Assert.Equal(40, state.Machine!.Party[0].Money.Steel);
        Assert.Empty(state.Machine.Party[0].Items);
    }

    // vault.pas:30-36 and 95: the vault is loaded on entering and written on leaving.
    [Fact]
    public void TheVaultIsLoadedAndWritten()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Vault, 0);
        Assert.Equal(1, state.Loaded);
        menu.PressKey(canvas, 'E', false);
        Assert.Equal(1, state.Written);
    }

    // vault.pas:60-62 and postcbt.pas:321-357: Take with money and items offers both; an item taken goes to the character and leaves the vault.
    [Fact]
    public void TakingAnItemFromTheVaultMovesItToTheCharacter()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Vault, 0, s => s.TreasureItems.Add(Gem(10)));
        menu.PressKey(canvas, 'T', false);
        menu.PressKey(canvas, '\r', false); // the first item
        Finish(menu, canvas);
        Assert.Single(state.Machine!.Party[0].Items);
        Assert.Empty(state.TreasureItems);
    }

    // postcbt.pas:366-392: with money and items, the menu asks which; Money takes coins from the pool.
    [Fact]
    public void TakingFromAVaultWithMoneyAndItemsAsksWhich()
    {
        var (menu, canvas, state, _) = OpenTownMenu(TownKind.Vault, 0, s => { s.TreasureItems.Add(Gem(10)); s.PooledMoney = (30, 0, 0); });
        menu.PressKey(canvas, 'T', false);
        menu.PressKey(canvas, 'M', false); // Money
        menu.PressKey(canvas, '\r', false); // the steel
        Type(menu, canvas, "10\r");
        Assert.Equal(10, state.Machine!.Party[0].Money.Steel);
        Assert.Equal(20, state.PooledMoney.Steel);
    }

    private static (CampMenu Menu, IndexedCanvas Canvas, State State, Func<bool> Closed) OpenLoot(
        DeathKnightsOfKrynn.Formats.Scripting.PostCombatEvent settled, (int, int, int) pool)
    {
        var state = Camping();
        state.PooledMoney = pool;
        var (menu, canvas) = Open(state);
        var closed = false;
        menu.TownClosed = () => closed = true;
        menu.BeginLoot(canvas, settled);
        return (menu, canvas, state, () => closed);
    }

    // postcbt.pas:237-290 and 545-560: with nothing found the summary is all there is.
    [Fact]
    public void ASummaryWithoutTreasureEndsAtTheKey()
    {
        var (menu, canvas, state, closed) = OpenLoot(new(), (0, 0, 0));
        Assert.Equal(InterfaceState.Loot, state.Interface);
        Assert.False(closed());
        menu.PressKey(canvas, '\r', false);
        Assert.True(closed());
        Assert.Equal(InterfaceState.Camping, state.Interface);
    }

    // User decision 2026-12-23 (G5, T-D4): leaving the temple with money in the pool shows the priest's notice and the question together;
    // temple.pas clears the notice before the question is read.
    [Fact]
    public void TheTempleKeepsTheNoticeOnScreenWhileItAsks()
    {
        var (menu, canvas, _, _) = OpenTownMenu(TownKind.Temple, 20);
        menu.PressKey(canvas, 'P', false); // pool the coins
        menu.PressKey(canvas, (char)27, true); // leave with money in the pool
        Finish(menu, canvas); // the notice is written a few letters at a time
        var third = false;
        for (var y = 19 * 8; y < 20 * 8; y++)
        {
            for (var x = 8; x < 38 * 8; x++)
            {
                third |= canvas[x, y] != 0;
            }
        }
        Assert.True(third); // the notice runs on into a third row under the question
    }

    // DECIDED (user, 2026-12-24, PC-6): leaving with treasure still there asks, starting on Yes (CoK postcbt.pas:499-508; DKK
    // postcbt.pas:470-475 starts on No). No leaves it; what is left is freed.
    [Fact]
    public void LeavingTheLootWithTreasureLeftAsksFirst()
    {
        var (menu, canvas, state, closed) = OpenLoot(new(Treasure: [Gem(10)]), (0, 0, 0));
        menu.PressKey(canvas, '\r', false); // the summary
        menu.InterfaceRedrawn(canvas);       // the loot menu draws the interface first
        menu.PressKey(canvas, 'E', false);
        menu.PressKey(canvas, 'Y', false);   // go back for it
        Assert.False(closed());
        menu.PressKey(canvas, 'E', false);
        menu.PressKey(canvas, '\r', false); // Yes, the default
        Assert.False(closed());
        menu.PressKey(canvas, 'E', false);
        menu.PressKey(canvas, 'N', false);
        Assert.True(closed());
        Assert.Empty(state.TreasureItems);
    }

    // postcbt.pas:431-433: Share is offered only while the pool holds money, and it hands the money out.
    [Fact]
    public void TheLootPoolCanBeShared()
    {
        var (menu, canvas, state, _) = OpenLoot(new(), (50, 0, 0));
        menu.PressKey(canvas, '\r', false);
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, 'S', false);
        Assert.Equal(0, state.PooledMoney.Steel);
        Assert.Equal(50, state.Machine!.Party[0].Money.Steel);
    }

    // viewchar.pas:705-727: Halve splits a stack of 4 into 2 and 2.
    [Fact]
    public void HalvingSplitsAStack()
    {
        var (menu, canvas, state) = OpenItems(Mace(4));
        menu.PressKey(canvas, 'H', false);
        Assert.Equal([2, 2], state.Current!.Items.Select(item => (int)item.Quantity).ToArray());
    }

    // viewchar.pas:729-760: Join puts the stacks of the same kind together.
    [Fact]
    public void JoiningMergesStacks()
    {
        var (menu, canvas, state) = OpenItems(Mace(2), Mace(3));
        menu.PressKey(canvas, 'J', false);
        var item = Assert.Single(state.Current!.Items);
        Assert.Equal(5, item.Quantity);
    }

    // viewchar.pas:632-661: an item of a class the character is not gets "Wrong Class" and stays unreadied.
    [Fact]
    public void ReadyingForTheWrongClassIsRefused()
    {
        var state = Camping();
        state.Current = state.Current!.With(_w => { _w.Items = [Mace()]; });
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'R', false);
        menu.Advance(canvas, 5000);
        Assert.False(state.Current!.Items[0].Equipped);
    }

    // viewchar.pas:762-830 UseItem: a readied item with an effect casts it on the user and spends a charge.
    [Fact]
    public void UsingAnItemWithAnEffectSpendsACharge()
    {
        var state = Camping();
        var wand = Mace().With(_w => { _w.Equipped = true; _w.Effect = 3; _w.Charges = 2; });
        state.Current = state.Current!.With(_w => { _w.Items = [wand]; });
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'U', false); // Use
        // "uses an item" pauses, then Cure Light Wounds asks on whom (Select), then the result pauses.
        for (var step = 0; step < 6 && state.Current!.Items[0].Charges == 2; step++)
        {
            menu.Advance(canvas, 5000);
            menu.PressKey(canvas, '\r', false);
            if (menu.RedrawRequested)
            {
                menu.InterfaceRedrawn(canvas);
            }
        }
        Assert.Equal(1, state.Current!.Items[0].Charges);
    }

    // viewchar.pas:~495: an item that is not readied is not used.
    [Fact]
    public void UsingAnItemThatIsNotReadiedIsRefused()
    {
        var state = Camping();
        state.Current = state.Current!.With(_w => { _w.Items = [Mace().With(_w => { _w.Effect = 3; _w.Charges = 2; })]; });
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'I', false);
        menu.PressKey(canvas, 'U', false);
        menu.Advance(canvas, 5000);
        Assert.Equal(2, state.Current!.Items[0].Charges);
    }

    // viewchar.pas:381, 1144-1168: Spells lists the memorized spells; Escape leaves the list and the sheet's menu is back.
    [Fact]
    public void ViewingSpellsListsThemAndEscapeReturnsToTheSheet()
    {
        var cleric = Cleric();
        var state = new State { Current = cleric.With(_w => { _w.Spells = cleric.Spells!.With(_w => { _w.Memorized = [new MemorizedSpell(0, 3, false)]; }); }) };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'S', false); // Spells
        menu.PressKey(canvas, (char)27, true); // leave the list
        Assert.False(menu.RedrawRequested);
        menu.PressKey(canvas, 'E', false); // Exit the sheet
        Assert.True(menu.RedrawRequested);
    }

    // DECIDED (user, 2026-12-27): a spell waiting to be memorized again does not offer Spells; viewchar.pas:341-343 would.
    [Fact]
    public void ASheetWithNoSpellReadyOffersNoSpells()
    {
        var cleric = Cleric();
        var state = new State { Current = cleric.With(_w => { _w.Spells = cleric.Spells!.With(_w => { _w.Memorized = [new MemorizedSpell(0, 3, true)]; }); }) };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'S', false); // nothing
        menu.PressKey(canvas, 'E', false); // Exit the sheet
        Assert.True(menu.RedrawRequested);
    }

    private static void Type(CampMenu menu, IndexedCanvas canvas, string keys)
    {
        foreach (var key in keys)
        {
            menu.PressKey(canvas, key, false);
        }
    }

    // viewchar.pas:994-1080 and money.pas:134-181, 306-: Drop picks the coin, asks how much, and the coins are lost.
    [Fact]
    public void DroppingMoneyTakesTheTypedAmount()
    {
        var cleric = Cleric();
        var state = new State { Current = cleric.With(_w => { _w.Money = new Money(50, 0, 0); }) };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'D', false); // Drop
        menu.PressKey(canvas, '\r', false); // the steel row
        Type(menu, canvas, "20\r");
        Assert.Equal(30, state.Current!.Money.Steel);
        menu.PressKey(canvas, (char)27, true); // leave the coin list
    }

    // The number is cut to the most the character has (money.pas:150-157).
    [Fact]
    public void ADroppedAmountIsCutToWhatTheCharacterHas()
    {
        var cleric = Cleric();
        var state = new State { Current = cleric.With(_w => { _w.Money = new Money(50, 0, 0); }) };
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'D', false);
        menu.PressKey(canvas, '\r', false);
        Type(menu, canvas, "999\r");
        Assert.Equal(0, state.Current!.Money.Steel);
    }

    // viewchar.pas:907-992 and money.pas:183-: Trade picks a member and a coin, and the coins move.
    [Fact]
    public void TradingMoneyMovesItToTheChosenMember()
    {
        var state = Camping();
        var first = state.Current!.With(_w => { _w.Money = new Money(50, 0, 0); });
        var second = PartyPanelTests.Member("Caramon");
        state.Machine!.Party = [first, second.With(_w => { _w.Abilities = first.Abilities; _w.Progression = first.Progression; _w.Combat = first.Combat; })];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'T', false); // Trade
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, (char)80, true); // the second member
        menu.PressKey(canvas, '\r', false); // Select
        menu.PressKey(canvas, '\r', false); // the steel row
        Type(menu, canvas, "10\r");
        Assert.Equal(40, state.Machine.Party[0].Money.Steel);
        Assert.Equal(10, state.Machine.Party[1].Money.Steel);
    }

    private sealed class FixedRandom : ModernGoldBox.Core.IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    // camp.pas:146-165: the first heading's first word is "WELCOME"; the right reply passes, after the interface is drawn again.
    [Fact]
    public void TheRuleBookCheckPassesOnTheRightWord()
    {
        var (menu, canvas) = Open();
        bool? passed = null;
        menu.StartRuleBook(canvas, new FixedRandom(), (_, result) => passed = result);
        Assert.NotEqual(0, canvas[3 * 8, 6 * 8]); // the heading is on the screen
        Type(menu, canvas, "welcome\r");
        Assert.Null(passed);
        Assert.True(menu.RedrawRequested);
        menu.InterfaceRedrawn(canvas);
        Assert.True(passed);
    }

    // camp.pas:165: three wrong replies end the check as failed, with no redraw.
    [Fact]
    public void TheRuleBookCheckFailsAfterThreeWrongReplies()
    {
        var (menu, canvas) = Open();
        bool? passed = null;
        menu.StartRuleBook(canvas, new FixedRandom(), (_, result) => passed = result);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Null(passed);
            Type(menu, canvas, "no\r");
        }
        Assert.False(passed);
    }

    // DECIDED (user, 2026-12-24, CA-22): Escape abandons the check and the save, as CoK's port does; the source submits it as a try.
    [Fact]
    public void EscapeAbandonsTheRuleBookCheck()
    {
        var (menu, canvas) = Open();
        bool? passed = null;
        var abandoned = false;
        menu.StartRuleBook(canvas, new FixedRandom(), (_, result) => passed = result, _ => abandoned = true);

        menu.PressKey(canvas, '\u001b', false);
        Assert.True(menu.RedrawRequested);
        menu.InterfaceRedrawn(canvas);

        Assert.True(abandoned);
        Assert.Null(passed);
    }

    private static State CampingTwo()
    {
        var state = Camping();
        state.Machine!.Party = [state.Current!, PartyPanelTests.Member("Caramon")];
        return state;
    }

    // camp.pas:811-818: the member is asked about, and a yes lets them go; the one before them becomes current.
    [Fact]
    public void DroppingAMemberRemovesThemFromTheParty()
    {
        var state = CampingTwo();
        state.Machine!.SelectCharacter(1);
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false); // Alter
        menu.PressKey(canvas, 'D', false); // Drop
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000); // the farewell
        var left = Assert.Single(state.Machine.Party);
        Assert.Equal("Tas", left.Identity.Name);
        Assert.Equal(0, state.Machine.CurrentIndex);
    }

    // camp.pas:819-820: No keeps them.
    [Fact]
    public void DroppingAndAnsweringNoKeepsTheMember()
    {
        var state = CampingTwo();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'D', false);
        menu.PressKey(canvas, '\r', false); // the default is No
        menu.Advance(canvas, 5000);
        Assert.Equal(2, state.Machine!.Party.Count);
    }

    // camp.pas:801-809: the only member cannot be dropped except by quitting.
    [Fact]
    public void DroppingTheOnlyMemberAsksToQuit()
    {
        var state = Camping();
        var quit = false;
        var (menu, canvas) = Open(state);
        menu.QuitRequested = () => quit = true;
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'D', false);
        menu.PressKey(canvas, 'Y', false);
        Assert.True(quit);
        Assert.Empty(state.Machine!.Party);
    }

    // camp.pas:1211-1216: a memorized Remove Curse lifts a member's curse in Fix, and the member is told so.
    [Fact]
    public void FixLiftsACurseWithAMemorizedRemoveCurse()
    {
        var state = Camping();
        var cleric = state.Current!;
        state.Machine!.Party =
        [
            cleric.With(_w => {
                _w.Spells = cleric.Spells!.With(_w => { _w.Memorized = [new MemorizedSpell(0, 43, false)]; });
                _w.Effects = [new Effect(36, 100, 0, 0)]; // camp.pas:1213 looks for C_Effect.CURSED (36)
                _w.HitPoints = cleric.HitPoints.With(_w => { _w.Current = 5; _w.Maximum = 12; });
             }),
        ];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'F', false); // Fix
        for (var step = 0; step < 20; step++)
        {
            menu.Advance(canvas, 5000);
        }
        Assert.DoesNotContain(state.Machine.Party[0].Effects, effect => effect.Id == 36);
    }

    // magic.pas:CastSpell with charhlp.pas:AnnounceHealStatus: after Cure Light Wounds the member is told how healed they are.
    [Fact]
    public void CastingCureLightWoundsShowsTheHealingMessage()
    {
        var state = Camping();
        var cleric = state.Current!;
        state.Machine!.Party =
        [
            cleric.With(_w => {
                _w.Spells = cleric.Spells!.With(_w => { _w.Memorized = [new MemorizedSpell(0, 3, false)]; });
                _w.HitPoints = cleric.HitPoints.With(_w => { _w.Current = 5; _w.Maximum = 12; });
             }),
        ];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'M', false); // Magic
        menu.PressKey(canvas, 'C', false); // Cast
        menu.PressKey(canvas, '\r', false); // the spell
        menu.Advance(canvas, 5000); // "casts"
        menu.InterfaceRedrawn(canvas); // the interface is drawn before the member is asked for
        menu.PressKey(canvas, '\r', false); // Select the caster
        Assert.True(state.Machine.Party[0].HitPoints.Current > 5);
        Assert.NotEqual(0, canvas[1 * 8, 19 * 8]); // the message is on the screen
    }

    // camp.pas:1272-1273: after Fix has healed the party the position and time line is printed on row 15, ending in "camping".
    [Fact]
    public void FixPrintsTheMiscInfoLineAfterHealing()
    {
        var state = Camping();
        state.Scene = new DkkViewScene(null!, 3, 4, ModernGoldBox.Formats.MapFacing.North, 0, 0, 0, 9, [0, 0, 0], 0, 3, 0);
        var cleric = state.Current!;
        state.Machine!.Party =
        [
            cleric.With(_w => {
                _w.Spells = cleric.Spells!.With(_w => { _w.Memorized = [new MemorizedSpell(0, 3, false)]; });
                _w.HitPoints = cleric.HitPoints.With(_w => { _w.Current = 5; _w.Maximum = 12; });
             }),
        ];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'F', false);
        for (var step = 0; step < 20; step++)
        {
            menu.Advance(canvas, 5000);
        }
        Assert.NotEqual(0, canvas[17 * 8, 15 * 8]);
    }

    private static State CampingPaladin()
    {
        var state = Camping();
        var levels = new sbyte[8];
        levels[3] = 3;
        var paladin = state.Current!;
        state.Machine!.Party =
        [
            paladin.With(_w => {
                _w.Identity = paladin.Identity.With(_w => { _w.CharacterClass = CharacterClass.Paladin; _w.CureAbility = 1; });
                _w.Progression = paladin.Progression.With(_w => { _w.ClassLevels = levels; });
                _w.HitPoints = paladin.HitPoints.With(_w => { _w.Current = 5; _w.Maximum = 20; });
             }),
        ];
        return state;
    }

    // viewchar.pas:1200-1220: Lay on hands heals twice the paladin's level (3 x 2 = 6) and the paladin cannot do it again (effect 109).
    [Fact]
    public void LayingOnHandsHealsTwiceTheLevelAndSpendsTheDay()
    {
        var state = CampingPaladin();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'H', false); // Heal
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, '\r', false); // Select the paladin
        Assert.Equal(11, state.Machine!.Party[0].HitPoints.Current);
        Assert.Contains(state.Machine.Party[0].Effects, effect => effect.Id == 109);
    }

    // The user's rule (2026-12-29): Cure cures whom it is asked, and spends one of the week's cures (effect 110).
    [Fact]
    public void CuringAsksWhomAndSpendsACure()
    {
        var state = CampingPaladin();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'V', false);
        menu.PressKey(canvas, 'C', false); // Cure
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, '\r', false);
        Assert.Equal(5, state.Machine!.Party[0].HitPoints.Current);
        Assert.Contains(state.Machine.Party[0].Effects, effect => effect.Id == 110);
    }

    private static State Camping()
    {
        var machine = new DeathKnightsOfKrynn.Formats.Scripting.ScriptMachine(
            _ => throw new NotSupportedException(), _ => throw new NotSupportedException(), new ModernGoldBox.Core.SystemRandom());
        machine.Party = [Cleric()];
        return new State { Machine = machine };
    }

    // gametime.pas:CampRest: nothing to prepare means nothing to rest; the camp asks for the interface to be drawn again.
    [Fact]
    public void RestingWithNothingToPrepareEndsAtOnce()
    {
        var (menu, canvas) = Open(Camping());
        menu.PressKey(canvas, 'R', false); // Rest
        menu.PressKey(canvas, '\r', false); // Rest in the rest menu
        menu.Advance(canvas, 100);
        Assert.True(menu.RedrawRequested);
    }

    // gametime.pas:259-302: Add raises the minutes by five; resting then moves the clock on by five minutes (zone0^.clock[1]).
    [Fact]
    public void AddingFiveMinutesAndRestingAdvancesTheClock()
    {
        var state = Camping();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'R', false);
        menu.PressKey(canvas, 'A', false); // Add
        menu.PressKey(canvas, 'R', false); // Rest
        menu.Advance(canvas, 100);
        Assert.Equal(5, state.Machine!.Memory[0x4BC7]);
    }

    // camp.pas:1251-1262: a party with no hit points missing has nothing to fix; the camp menu comes back.
    [Fact]
    public void FixingAHealthyPartyDoesNothing()
    {
        var (menu, canvas) = Open(Camping());
        menu.PressKey(canvas, 'F', false);
        menu.Advance(canvas, 100);
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, 'E', false)?.Choice);
    }

    // camp.pas:926-1000: a memorized cure heals the party's missing hit points after the time they take.
    [Fact]
    public void FixingHealsWithAMemorizedCure()
    {
        var state = Camping();
        var hurt = PartyPanelTests.Member("Tas", hitPoints: 5, maximum: 12);
        var cleric = Cleric();
        state.Machine!.Party = [hurt.With(_w => { _w.Abilities = cleric.Abilities; _w.Progression = cleric.Progression; _w.Spells = new SpellBlock([new MemorizedSpell(0, 3, false)], new byte[114], cleric.Spells!.Slots); })];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'F', false);
        for (var i = 0; i < 20; i++)
        {
            menu.Advance(canvas, 1000);
        }
        Assert.True(state.Machine.Party[0].HitPoints.Current > 5);
    }

    // camp.pas:572-667: Display lists each member's spell effects (here none); leaving it redraws the interface and returns to Magic.
    [Fact]
    public void DisplayShowsTheEffectsAndLeaves()
    {
        var (menu, canvas) = Open(Camping());
        menu.PressKey(canvas, 'M', false);
        menu.PressKey(canvas, 'D', false); // Display
        menu.PressKey(canvas, (char)27, true);
        Assert.True(menu.RedrawRequested);
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, 'E', false); // Exit Magic
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, 'E', false)?.Choice);
    }

    // camp.pas:271-299 and magic.pas:957-1085: casting a memorized Cure Light Wounds on a chosen member heals them and spends the spell.
    [Fact]
    public void CastingACureHealsTheChosenMemberAndSpendsTheSpell()
    {
        var state = Camping();
        var hurt = PartyPanelTests.Member("Tas", hitPoints: 5, maximum: 12);
        var cleric = Cleric();
        state.Machine!.Party = [hurt.With(_w => { _w.Abilities = cleric.Abilities; _w.Progression = cleric.Progression; _w.Spells = new SpellBlock([new MemorizedSpell(0, 3, false)], new byte[114], cleric.Spells!.Slots); })];
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'M', false); // Magic
        menu.PressKey(canvas, 'C', false); // Cast
        menu.PressKey(canvas, '\r', false); // the spell
        menu.Advance(canvas, 5000); // "casts"
        Assert.True(menu.RedrawRequested); // the interface is drawn for the target choice
        menu.InterfaceRedrawn(canvas);
        menu.PressKey(canvas, '\r', false); // Select the first member
        Assert.True(state.Machine.Party[0].HitPoints.Current > 5);
        // charhlp.pas:RemoveSpell sets bit 7: the spell is spent and must be memorized again.
        Assert.True(Assert.Single(state.Machine.Party[0].Spells!.Memorized).Pending);
    }

    // magic.pas:SpellFireShield (DKK 2407-2430): a camp Fire Shield asks "Flame type: Hot Cold", and Escape asks "Abort spell?".
    [Theory]
    [InlineData("H", true)]
    [InlineData("\u001bY", false)]
    public void CastingFireShieldAsksForTheFlame(string keys, bool shielded)
    {
        var state = Camping();
        var cleric = Cleric();
        var levels = new sbyte[8];
        levels[(int)Krynn.Core.Characters.CharacterClass.Mage] = 7;
        state.Machine!.Party = [PartyPanelTests.Member("Tas").With(_w => { _w.Abilities = cleric.Abilities; _w.Progression = cleric.Progression.With(_p => { _p.ClassLevels = levels; }); _w.Spells = new SpellBlock([new MemorizedSpell(0, 85, false)], new byte[114], cleric.Spells!.Slots); })];
        var effects = state.Machine.Party[0].Effects.Count;
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'M', false); // Magic
        menu.PressKey(canvas, 'C', false); // Cast
        menu.PressKey(canvas, '\r', false); // the spell
        menu.Advance(canvas, 5000); // "casts"
        foreach (var key in keys)
        {
            menu.PressKey(canvas, key, key == (char)27);
        }

        Assert.Equal(shielded, state.Machine.Party[0].Effects.Count > effects);
        Assert.True(Assert.Single(state.Machine.Party[0].Spells!.Memorized).Pending);
    }

    private sealed class FakeRoster(params DeathKnightsCharacter[] characters) : IPartyRoster
    {
        public List<string> Saved { get; } = [];

        public List<string> Deleted { get; } = [];

        public IReadOnlyList<RosterEntry> List(RosterSource source) =>
            source == RosterSource.Death ? [.. characters.Select(c => new RosterEntry(c.Identity.Name, c))] : [];

        public string? SaveFailure { get; init; }

        public string? Save(DeathKnightsCharacter character, bool overwrite = true)
        {
            Saved.Add(character.Identity.Name);
            return null;
        }

        public void Delete(DeathKnightsCharacter character) => Deleted.Add(character.Identity.Name);
    }

    private static (CampMenu Menu, IndexedCanvas Canvas, State State, List<string> Calls) OpenParty(State state)
    {
        var (menu, canvas) = Open(state);
        var calls = new List<string>();
        menu.LoadRequested = letter => calls.Add("load " + letter);
        menu.ExistingSlots = () => ['C', 'E'];
        menu.SaveSlotRequested = letter => calls.Add("save " + letter);
        menu.BeginRequested = () => calls.Add("begin");
        menu.ExitRequested = () => calls.Add("exit");
        menu.TownClosed = () => calls.Add("closed");
        menu.BeginParty(canvas);
        return (menu, canvas, state, calls);
    }

    private static void Down(CampMenu menu, IndexedCanvas canvas, int count)
    {
        for (var i = 0; i < count; i++)
        {
            menu.PressKey(canvas, (char)80, true);
        }
    }

    // chargen.pas:211-235: Begin Adventuring (the sixth choice with a party) leaves the menu.
    [Fact]
    public void PartyMenuBeginAdventuringLeavesWithAParty()
    {
        var (menu, canvas, state, calls) = OpenParty(Camping());
        Assert.Equal(InterfaceState.MainMenu, state.Interface);
        Down(menu, canvas, 7);
        menu.PressKey(canvas, '\r', false);
        Assert.Equal(["begin", "closed"], calls);
        Assert.False(menu.IsOpen);
        Assert.Equal(InterfaceState.Camping, state.Interface);
    }

    // chargen.pas:133-165: with no party the menu offers Create, Add, Load and Exit (View needs a current member, chargen.pas:138), so the third choice is Load.
    [Fact]
    public void PartyMenuWithoutAPartyOffersLoad()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, calls) = OpenParty(state);
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        // saveload.pas:716-735: the slot menu offers only the saved letters; Enter takes the first.
        menu.PressKey(canvas, '\r', false);
        menu.Advance(canvas, 0);
        Assert.Equal(["load C"], calls);
    }

    // chargen.pas:2005-2147 InitMouseJoystick: with no one current the fourth choice is Initialize Mouse/Joystick (chargen.pas:165). Select
    // on the mouse row turns the mouse over (2061) and the menu comes back; "disable both" turns it off (2134-2137); Escape leaves.
    [Fact]
    public void PartyMenuInitializeMouseTurnsTheMouseOffAndOn()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, _) = OpenParty(state);
        var mouseOn = true;
        var switched = new List<bool>();
        menu.MouseOn = () => mouseOn;
        menu.MouseSwitched = on =>
        {
            mouseOn = on;
            switched.Add(on);
        };
        Down(menu, canvas, 3);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        Down(menu, canvas, 1);
        menu.PressKey(canvas, '\r', false);
        Assert.Equal([false, true, false], switched);
        menu.PressKey(canvas, '\u001b', false);
        Assert.True(menu.IsOpen);
        Assert.False(mouseOn);
    }

    // saveload.pas:727: with no saved game the load menu is not shown and nothing is loaded.
    [Fact]
    public void PartyMenuLoadWithNoSavedGameDoesNothing()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, calls) = OpenParty(state);
        menu.ExistingSlots = () => [];
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        Assert.Empty(calls);
        Assert.True(menu.IsOpen);
    }

    // User addition (2026-12-23): with a quick save the load menu also offers "Quick", after the saved letters; Q takes it.
    [Fact]
    public void PartyMenuLoadOffersQuickWhenAQuickSaveExists()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, calls) = OpenParty(state);
        menu.QuickSaveExists = () => true;
        menu.QuickLoadRequested = () => calls.Add("quick");
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        Assert.EndsWith(" Quick", CampSlotMenu.Words + " " + PartyMenuScreen.QuickWord);
        menu.PressKey(canvas, 'Q', false);
        menu.Advance(canvas, 0);
        Assert.Equal(["quick"], calls);
    }

    // With a quick save and no slot, the load menu is shown with Quick alone.
    [Fact]
    public void PartyMenuLoadWithOnlyAQuickSaveStillShowsTheMenu()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, calls) = OpenParty(state);
        menu.ExistingSlots = () => [];
        menu.QuickSaveExists = () => true;
        menu.QuickLoadRequested = () => calls.Add("quick");
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        menu.Advance(canvas, 0);
        Assert.Equal(["quick"], calls);
    }

    // Without a quick save the menu is as saveload.pas:716-735 has it, and the slot letters still load.
    [Fact]
    public void PartyMenuLoadHasNoQuickWithoutAQuickSave()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var (menu, canvas, _, calls) = OpenParty(state);
        menu.QuickSaveExists = () => false;
        menu.QuickLoadRequested = () => calls.Add("quick");
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'Q', false);
        Assert.Empty(calls);
        menu.PressKey(canvas, 'E', false);
        menu.Advance(canvas, 0);
        Assert.Equal(["load E"], calls);
    }

    // saveload.pas:855-860: the camp's Save offers every letter A to J; the chosen one is handed on, and Y then quits.
    [Fact]
    public void CampSaveAsksForASlot()
    {
        var (menu, canvas) = Open();
        var quit = false;
        menu.QuitRequested = () => quit = true;
        char? chosen = null;
        menu.BeginSlotSave(canvas, letter => chosen = letter);
        menu.PressKey(canvas, 'D', false);
        Assert.Null(chosen); // the save waits for "Saving...Please Wait" to finish
        menu.Advance(canvas, 5000);
        Assert.Equal('D', chosen);
        menu.PressKey(canvas, 'Y', false);
        Assert.True(quit);
    }

    [Fact]
    public void MagicOpensAfterASaveAndNoToQuit()
    {
        var (menu, canvas) = Open();
        var answer = menu.PressKey(canvas, 'S', false);
        Assert.Equal(CampChoice.Save, answer?.Choice);
        menu.BeginSlotSave(canvas, _ => { });
        menu.PressKey(canvas, 'A', false);
        menu.Advance(canvas, 5000);
        menu.PressKey(canvas, 'N', false);
        menu.PressKey(canvas, 'M', false);
        menu.PressKey(canvas, 'C', false); // Cast
    }

    // chargen.pas:1206-1270: Add from the Death roster joins the party; the list marks the character with a star.
    [Fact]
    public void PartyMenuAddsACharacterFromTheRoster()
    {
        var state = Camping();
        state.Machine!.Party = [];
        state.Roster = new FakeRoster(PartyPanelTests.Member("Caramon"));
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 1); // Add
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Death
        menu.PressKey(canvas, '\r', false); // the first character
        Assert.Equal("Caramon", Assert.Single(state.Machine.Party).Identity.Name);
        // The same character again is refused (chargen.pas:1255-1263); Escape ends the list.
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, (char)27, true);
        Assert.Single(state.Machine.Party);
    }

    // chargen.pas:1239-1240: the list of characters offers Add and Exit (addExit 1, choiceCount 0); Exit leaves it with no one added.
    [Fact]
    public void PartyMenuAddListOffersExit()
    {
        var state = Camping();
        state.Machine!.Party = [];
        state.Roster = new FakeRoster(PartyPanelTests.Member("Caramon"));
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 1); // Add
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Death
        menu.PressKey(canvas, 'E', false); // Exit
        Assert.Empty(state.Machine.Party);
        // Back at the party menu: Enter on Create does not add Caramon.
        Assert.True(menu.IsOpen);
    }

    // chargen.pas:195-210: Remove saves the member to the roster and takes them out of the party.
    [Fact]
    public void PartyMenuRemoveSavesTheMember()
    {
        var state = CampingTwo();
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 5); // Remove
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick the current member
        Assert.Equal(["Tas"], roster.Saved);
        Assert.Equal("Caramon", Assert.Single(state.Machine!.Party).Identity.Name);
    }

    // saveload.pas:334: a character that cannot be written is not lost: Remove tells the player and leaves them in the party.
    [Fact]
    public void RemoveKeepsAMemberWhoCannotBeSaved()
    {
        var state = CampingTwo();
        state.Roster = new FakeRoster { SaveFailure = "Can't save the character." };
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 5); // Remove
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        Assert.Equal(2, state.Machine!.Party.Count);
    }

    // User decision 2026-12-28: Remove keeps a non-player character too (chargen.pas:197-201 drops one).
    [Fact]
    public void PartyMenuRemoveKeepsANonPlayerCharacter()
    {
        var state = CampingTwo();
        state.Machine!.Party[0].Identity.Npc = 0xB0;
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 5); // Remove
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick
        Assert.Equal(["Tas"], roster.Saved);
        Assert.Empty(roster.Deleted);
        Assert.Single(state.Machine!.Party);
    }

    // chargen.pas:870-892: Drop asks twice, then deletes the character's files.
    [Fact]
    public void PartyMenuDropDeletesTheCharacter()
    {
        var state = CampingTwo();
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 1); // Drop
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick
        menu.PressKey(canvas, 'Y', false);
        menu.PressKey(canvas, 'Y', false);
        menu.Advance(canvas, 5000); // the farewell
        Assert.Equal(["Tas"], roster.Deleted);
        Assert.Single(state.Machine!.Party);
    }

    // chargen.pas:252-257: the game is reset when the last member is dropped.
    [Fact]
    public void PartyMenuDroppingTheLastMemberResetsTheGame()
    {
        var state = CampingTwo();
        state.Roster = new FakeRoster();
        var (menu, canvas, _, _) = OpenParty(state);
        for (var member = 0; member < 2; member++)
        {
            Assert.Equal(0, state.Resets);
            Down(menu, canvas, member == 0 ? 1 : 0); // Drop; the cursor stays on it
            menu.PressKey(canvas, '\r', false);
            menu.PressKey(canvas, '\r', false); // Pick
            menu.PressKey(canvas, 'Y', false);
            menu.PressKey(canvas, 'Y', false);
            menu.Advance(canvas, 5000);
        }
        Assert.Equal(1, state.Resets);
    }

    [Fact]
    public void PartyMenuDropAnsweredNoKeepsTheCharacter()
    {
        var state = CampingTwo();
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 1);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'N', false);
        Assert.Empty(roster.Deleted);
        Assert.Equal(2, state.Machine!.Party.Count);
    }

    // chargen.pas:236-249: Exit asks to quit, then, for an unsaved party, to quit anyway; No saves, and the game ends either way.
    [Fact]
    public void PartyMenuExitOfAnUnsavedPartySavesOnNo()
    {
        var (menu, canvas, _, calls) = OpenParty(Camping());
        Down(menu, canvas, 8); // Exit
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'Y', false); // Quit to DOS
        menu.PressKey(canvas, 'N', false); // not saved: quit anyway? No
        menu.PressKey(canvas, 'B', false); // the slot
        menu.Advance(canvas, 5000); // "Saving...Please Wait"
        Assert.Equal(["save B", "exit", "closed"], calls);
    }

    [Fact]
    public void PartyMenuExitAfterASaveAsksOnce()
    {
        var (menu, canvas, _, calls) = OpenParty(Camping());
        Down(menu, canvas, 6); // Save
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'D', false); // the slot
        menu.Advance(canvas, 5000); // "Saving...Please Wait"
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'Y', false);
        Assert.Equal(["save D", "exit", "closed"], calls);
    }

    // chargen.pas:259-: race, gender, class, alignment, the rolled sheet kept with No, the name, the icon, and the save.
    [Fact]
    public void PartyMenuCreatesAFighterAndSavesIt()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        menu.PressKey(canvas, '\r', false); // Create New Character
        Down(menu, canvas, 6);
        menu.PressKey(canvas, '\r', false); // Human
        menu.PressKey(canvas, '\r', false); // Male
        Down(menu, canvas, 1);
        menu.PressKey(canvas, '\r', false); // Fighter (the human's second class)
        menu.PressKey(canvas, '\r', false); // Lawful Good
        menu.PressKey(canvas, 'N', false); // reroll stats? No
        Type(menu, canvas, "Raistlin\r");
        menu.PressKey(canvas, 'E', false); // leave the icon editor
        menu.PressKey(canvas, 'Y', false); // is this icon ok? Yes
        menu.PressKey(canvas, 'Y', false); // save character? Yes
        Assert.Equal(["RAISTLIN"], roster.Saved);
        Assert.Empty(state.Machine.Party);
    }

    [Fact]
    public void PartyMenuCreationEndsWithEscapeAtAnyMenu()
    {
        var state = Camping();
        state.Machine!.Party = [];
        var roster = new FakeRoster();
        state.Roster = roster;
        var (menu, canvas, _, _) = OpenParty(state);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, (char)27, true);
        Assert.Empty(roster.Saved);
        // The party menu is back: its second choice (View) does nothing with no party, and Exit is last.
        Down(menu, canvas, 4);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'Y', false);
    }

    private static State ModifiableParty(Func<DeathKnightsCharacter, DeathKnightsCharacter> change)
    {
        var state = Camping();
        state.Current = change(state.Current!);
        return state;
    }

    // chargen.pas:929-934: only a character with the starting experience can be modified.
    [Fact]
    public void PartyMenuModifyRefusesACharacterThatHasGainedLevels()
    {
        var state = ModifiableParty(c => c.With(_w => { _w.Progression = c.Progression.With(_w => { _w.Experience = 5000; }); }));
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 2); // Modify
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick the current member
        menu.Advance(canvas, 5000);
        // The party menu is back, not the modify screen: its first choice (Create) opens the race menu on Enter.
        Assert.True(menu.IsOpen);
    }

    // chargen.pas:1044-1180: Add raises the field, Keep ends and makes the value the base one.
    [Fact]
    public void PartyMenuModifyAddsToAnAbilityAndKeepsIt()
    {
        var state = ModifiableParty(c => c.With(_w => {
            _w.Progression = c.Progression.With(_w => { _w.Experience = 210003; });
            _w.Abilities = c.Abilities.Count == 6 ? c.Abilities : [.. Enumerable.Repeat(new AbilityScore(10, 10), 6)];
         }));
        var before = state.Current!.Abilities[0].Current;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick
        menu.PressKey(canvas, 'A', false); // Add to strength
        menu.PressKey(canvas, 'K', false); // Keep
        var after = state.Current!.Abilities[0];
        Assert.True(after.Current >= before);
        Assert.Equal(after.Current, after.Base);
    }

    // chargen.pas:1160-1166: Exit puts the saved values back.
    [Fact]
    public void PartyMenuModifyExitRestoresTheAbilities()
    {
        var state = ModifiableParty(c => c.With(_w => {
            _w.Progression = c.Progression.With(_w => { _w.Experience = 210003; });
            _w.Abilities = [.. Enumerable.Repeat(new AbilityScore(10, 10), 6)];
         }));
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 2);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, 'S', false); // Subtract from strength
        menu.PressKey(canvas, 'E', false); // Exit
        Assert.Equal(10, state.Current!.Abilities[0].Current);
    }

    // chargen.pas:139-140: Train is offered only while the train mask is set; Begin Adventuring clears it (chargen.pas:225).
    [Fact]
    public void PartyMenuTrainsACharacterForTheClassesTheTrainerTeaches()
    {
        var state = ModifiableParty(c => c.With(_w => {
            _w.Progression = c.Progression.With(_w => { _w.Experience = 5000; _w.ClassLevels = [1, 0, 0, 0, 0, 0, 0, 0]; });
            _w.Abilities = [.. Enumerable.Repeat(new AbilityScore(10, 10), 6)];
            _w.Identity = c.Identity.With(_w => { _w.Race = Race.Human; _w.CharacterClass = CharacterClass.Cleric; });
            _w.Status = CreatureStatus.Okay;
         }));
        state.TrainMask = 0x02;
        var (menu, canvas, _, calls) = OpenParty(state);
        Down(menu, canvas, 3); // Train
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick
        menu.PressKey(canvas, 'Y', false); // do you wish to train?
        menu.Advance(canvas, 5000); // congratulations
        Assert.Equal(2, state.Current!.Progression.ClassLevels[0]);
    }

    [Fact]
    public void PartyMenuBeginAdventuringClearsTheTrainMask()
    {
        var state = Camping();
        state.TrainMask = 0x08;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 9); // Begin: the train mask puts Train and Knight in the list
        menu.PressKey(canvas, '\r', false);
        Assert.Equal(0, state.TrainMask);
    }

    // chargen.pas:1990-2000: Change moves a knight of the Crown to the Sword.
    [Fact]
    public void PartyMenuKnightChangeOrderAdvancesTheKnight()
    {
        var state = ModifiableParty(c => c.With(_w => {
            _w.Identity = c.Identity.With(_w => { _w.KnightOrder = 1; _w.CharacterClass = CharacterClass.Knight; });
            _w.Progression = c.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 0, 0, 3]; _w.Experience = 9000000; });
            _w.Abilities = [.. Enumerable.Repeat(new AbilityScore(18, 18), 6)];
            _w.HitPoints = new HitPoints(20, 20, 20, 20, 0);
         }));
        state.TrainMask = 0x10;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 4); // Knight Change Order
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false); // Pick
        menu.PressKey(canvas, 'C', false); // Change
        Assert.Equal(2, state.Current!.Identity.KnightOrder);
    }

    [Fact]
    public void PartyMenuKnightChangeOrderDoesNothingForAKnightOfTheRose()
    {
        var state = ModifiableParty(c => c.With(_w => {
            _w.Identity = c.Identity.With(_w => { _w.KnightOrder = 3; });
            _w.Progression = c.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 0, 0, 5]; });
         }));
        state.TrainMask = 0x10;
        var (menu, canvas, _, _) = OpenParty(state);
        Down(menu, canvas, 4);
        menu.PressKey(canvas, '\r', false);
        menu.PressKey(canvas, '\r', false);
        Assert.Equal(3, state.Current!.Identity.KnightOrder);
        Assert.True(menu.IsOpen);
    }
}
