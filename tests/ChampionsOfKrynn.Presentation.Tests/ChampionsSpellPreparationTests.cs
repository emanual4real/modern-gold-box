using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Camp;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// The camp's Memorize and Scribe menus (CoK camp.pas:454-601) on the shared screen, with the CoK camp session as its host.
public sealed class ChampionsSpellPreparationTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;

    // camp.pas:483-501: a full level stays in the list and choosing it again memorizes nothing; only Exit ends the choosing. Then the
    // pending list, whose Keep goes back to the Magic menu (camp.pas:505-508).
    [Fact]
    public void MemorizingStopsAtTheSlotsAndKeepGoesBackToTheMagicMenu()
    {
        var cleric = Cleric(slots: 2, SpellKind.BlessCleric);
        var camp = Open(cleric, scribe: false);

        Assert.Equal(SpellListFrame.Memorize, camp.Session.ListFrame);
        camp.Press(Enter);
        camp.Press(Enter);
        camp.Press(Enter);
        Assert.Equal(2, Count(cleric, SpellKind.BlessCleric));
        camp.Press(Escape);
        Assert.Equal(SpellListFrame.TitleInset, camp.Session.ListFrame);
        camp.Press(Enter);

        Assert.False(camp.Screen.IsOpen);
        Assert.True(camp.Screen.NeedsRedraw);
        camp.Session.LeaveSpellPreparation();
        Assert.Equal(CampScreenMode.Magic, camp.Session.Mode);
        Assert.Equal(1, camp.Session.Selection);
        Assert.All(cleric.Spells.Memorized.Where(slot => slot is not null), slot => Assert.True(slot!.Pending));
    }

    // camp.pas:477-486: the slot table is up with the list, before any key (border.pas:DrawMemorizeFrame clears only rows 1 to 16).
    [Fact]
    public void TheSlotTableShowsWithTheFirstList()
    {
        var camp = Open(Cleric(slots: 2, SpellKind.BlessCleric), scribe: false);

        var top = 18 * CanvasText.CellSize * camp.Canvas.Width;
        Assert.Contains(camp.Canvas.Pixels.Skip(top).Take(CanvasText.CellSize * camp.Canvas.Width), pixel => pixel != 0);
    }

    // camp.pas:463-470: rejecting the spells already pending clears them, and the choosing follows.
    [Fact]
    public void LeavingThePendingListClearsItAndChoosesAgain()
    {
        var cleric = Cleric(slots: 2, SpellKind.BlessCleric);
        cleric.Spells.SetMemorized(0, new(SpellKind.BlessCleric), pending: true);
        var camp = Open(cleric, scribe: false);

        camp.Press(Escape);

        Assert.Equal(0, Count(cleric, SpellKind.BlessCleric));
        Assert.Equal(SpellListFrame.Memorize, camp.Session.ListFrame);
        Assert.True(camp.Screen.IsOpen);
    }

    // magic.pas:662-668: a spell listed more than once shows " (n)".
    [Fact]
    public void ThePendingListCountsRepeatedSpells()
    {
        var cleric = Cleric(slots: 3, SpellKind.BlessCleric);
        for (var slot = 0; slot < 3; slot++)
        {
            cleric.Spells.SetMemorized(slot, new(SpellKind.BlessCleric), pending: true);
        }
        var camp = Open(cleric, scribe: false);

        var rows = camp.Session.SpellPreparation.List(SpellPreparationList.PendingMemorized)!;

        Assert.Single(rows, row => row.Name.EndsWith(" (3)", StringComparison.Ordinal));
    }

    // camp.pas:358-376 and 488-490: a new game's robe-1 mage has two bonus spells (gameinit.pas:122), which let the choice through.
    [Fact]
    public void TheRobeBonusAllowsTwoMoreMagicUserSpells()
    {
        var mage = Mage(slots: 1, robeOrder: 1);
        mage.Spells.SetKnown(new(SpellKind.MagicMissile), true);
        var camp = Open(mage, scribe: false);

        for (var press = 0; press < 4; press++)
        {
            camp.Press(Enter);
        }

        Assert.Equal(3, Count(mage, SpellKind.MagicMissile));
    }

    // SOURCE DEFECT (camp.pas:248-250): a level 7 spell would read past the slot table; the port refuses it.
    [Fact]
    public void ALevelSevenSpellIsRefused()
    {
        var cleric = Cleric(slots: 2, SpellKind.BlessCleric, SpellKind.Restoration);
        var host = Open(cleric, scribe: false).Session.SpellPreparation;
        var spells = host.List(SpellPreparationList.Known)!.Where(row => !row.Heading).ToList();

        Assert.Null(host.Memorize(spells.Count - 1));
        Assert.False(host.Memorize(0));
        Assert.Equal(1, Count(cleric, SpellKind.BlessCleric));
    }

    // camp.pas:546-601: choosing marks the scroll spell, Exit shows the pending scrolls, and the question keeps or clears them.
    [Theory]
    [InlineData('Y', true)]
    [InlineData('N', false)]
    public void ScribingAsksBeforeKeepingTheMarkedScrolls(char answer, bool kept)
    {
        var mage = Mage(slots: 1);
        AddScroll(mage);
        var camp = Open(mage, scribe: true);

        camp.Press(Enter);
        camp.Press(Escape);
        camp.Press(Escape);
        camp.Press(answer);

        Assert.False(camp.Screen.IsOpen);
        Assert.Equal(kept, Assert.IsType<ScrollData>(mage.Inventory[0].Variant).First.Pending);
        camp.Session.LeaveSpellPreparation();
        Assert.Equal(2, camp.Session.Selection);
    }

    // camp.pas:550-552: the message is shown over the camp screen and the menu ends without a redraw.
    [Fact]
    public void AMemberWithNoScrollsIsToldSoAndTheMenuEnds()
    {
        var camp = Open(Mage(slots: 1), scribe: true);

        Assert.True(camp.Screen.IsOpen);
        camp.Wait();

        Assert.False(camp.Screen.IsOpen);
        Assert.False(camp.Screen.NeedsRedraw);
        Assert.Equal(SpellListFrame.None, camp.Session.ListFrame);
    }

    [Fact]
    public void ADisabledMemberIsRefused()
    {
        var cleric = Cleric(slots: 1, SpellKind.BlessCleric);
        cleric.InPlay = false;
        var camp = Open(cleric, scribe: false);

        camp.Wait();

        Assert.False(camp.Screen.IsOpen);
        Assert.Equal(0, Count(cleric, SpellKind.BlessCleric));
    }

    private static int Count(Character character, SpellKind spell) =>
        character.Spells.Memorized.Count(slot => slot?.Spell == new SpellId(spell));

    private static Character Create(CharacterClass characterClass, byte robeOrder = 0) =>
        new(new(new(1), "Caster", Race.Human, characterClass, 0, 0) { RobeOrder = robeOrder }, new(), new());

    private static Character Cleric(byte slots, params SpellKind[] known)
    {
        var cleric = Create(CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, slots);
        foreach (var spell in known)
        {
            cleric.Spells.SetKnown(new(spell), true);
        }
        return cleric;
    }

    private static Character Mage(byte slots, byte robeOrder = 0)
    {
        var mage = Create(CharacterClass.Mage, robeOrder);
        mage.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(mage, 0);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.SpellSlots.Set(3, 1, slots);
        return mage;
    }

    private static void AddScroll(Character mage) =>
        mage.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(SpellKind.BurningHands), false), new(new(0), false), new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        });

    private static Camp Open(Character character, bool scribe)
    {
        var session = new CampScreenSession(new CampSession(new Party([character])), new FixedRandom());
        session.MoveSelection(2);
        session.Activate();
        session.MoveSelection(scribe ? 2 : 1);
        session.Activate();
        Assert.Equal(scribe ? CampScreenMode.Scribe : CampScreenMode.Memorize, session.Mode);

        var canvas = new IndexedCanvas(320, 200);
        var text = new CanvasText([.. Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * CanvasText.CellSize)]);
        var screen = new SpellPreparationScreen(text, new PartyRosterPanel(text), session.SpellPreparation);
        if (scribe)
        {
            screen.OpenScribe(canvas);
        }
        else
        {
            screen.OpenMemorize(canvas);
        }
        return new(session, screen, canvas);
    }

    private sealed record Camp(CampScreenSession Session, SpellPreparationScreen Screen, IndexedCanvas Canvas)
    {
        public void Press(char key) => Screen.PressKey(Canvas, key, false);

        public void Wait() => Screen.Advance(Canvas, 60_000);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
