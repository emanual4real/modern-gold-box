using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): InsertSpellEntry 658-, AddScrollSpellLine 618-, AddScrollSpells 736-, AddAllScrollSpells 756-,
// GenerateSpellList 775-, RemoveSpellFromScroll 2791-, SpellRemoveCurse 1840-; gdconsts.pas spellNames and spellLevelLabels.
public sealed class SpellListTests
{
    private static byte Spell(int level, int castClass, int skip = 0) =>
        (byte)Enumerable.Range(1, SpellTable.Count)
            .Where(id => SpellTable.Get((byte)id)!.Value is { } s && s.Level == level && s.CastClass == castClass && SpellNames.Get((byte)id) != "")
            .Skip(skip).First();

    private static string Name(byte spell) => SpellNames.Get(spell);

    [Fact]
    public void NamesAndLabelsComeFromTheTable()
    {
        Assert.Equal("Bless", SpellNames.Get(1));
        Assert.Equal("Silence, 15' Radius", SpellNames.Get(25));
        Assert.Equal("", SpellNames.Get(36));
        Assert.Equal("", SpellNames.Get(0));
        Assert.Equal("1st Level", SpellNames.LevelLabels[1]);
        Assert.Equal("Special", SpellNames.LevelLabels[0]);
    }

    [Fact]
    public void InsertSortsByLevelAndKeepsSameLevelsInTheOrderOffered()
    {
        var high = Spell(2, 3);
        var low = Spell(1, 3);
        var low2 = Spell(1, 3, 1);
        var list = new SpellList();

        list.Insert(high);
        list.Insert(low);
        list.Insert(low2);

        Assert.Equal([low, low2, high], list.EntrySpellIds.Take(3));
        Assert.Equal(["  " + Name(low), "  " + Name(low2), "  " + Name(high)], list.Rows.Select(r => r.Name));
    }

    [Fact]
    public void ARepeatCountsUpTheRowAndAStarMarksIt()
    {
        var spell = Spell(1, 3);
        var list = new SpellList();

        list.Insert(spell);
        list.Insert(spell);
        list.Insert((byte)(spell | 0x80));

        Assert.Single(list.Rows);
        Assert.Equal(" *" + Name(spell) + " (3)", list.Rows[0].Name);
        Assert.Equal(3, list.EntryCopies[0]);
    }

    [Fact]
    public void HeadingsGoInFrontOfEachRunOfALevel()
    {
        var list = new SpellList();
        var a = Spell(2, 3);
        var b = Spell(1, 3);
        var c = Spell(1, 3, 1);
        foreach (var spell in new[] { a, b, c })
        {
            list.Insert(spell);
        }

        list.AddHeadings();

        Assert.Equal(
            [("1st Level", true), ("  " + Name(b), false), ("  " + Name(c), false), ("2nd Level", true), ("  " + Name(a), false)],
            list.Rows.Select(r => (r.Name, r.Heading)));
    }

    [Fact]
    public void AnEmptyListGetsNoHeading()
    {
        var list = new SpellList();
        list.AddHeadings();
        Assert.Empty(list.Rows);
    }

    [Fact]
    public void ScrollLinesKeepScrollOrderAndHeadAChangeOfLevel()
    {
        var a = Spell(2, 3);
        var a2 = Spell(2, 3, 1);
        var b = Spell(1, 3);
        var list = new SpellList();

        list.AddScrollLine(a);
        list.AddScrollLine((byte)(a2 | 0x80));
        list.AddScrollLine(b);

        Assert.Equal(
            [("2nd Level", true), ("  " + Name(a), false), (" *" + Name(a2), false), ("1st Level", true), ("  " + Name(b), false)],
            list.Rows.Select(r => (r.Name, r.Heading)));
        Assert.Equal([a, a2, b], list.EntrySpellIds.Take(3));
    }

    [Fact]
    public void AFirstScrollSpellOfLevelZeroHasNoHeading()
    {
        var special = (byte)Enumerable.Range(1, SpellTable.Count).First(id => SpellTable.Get((byte)id)!.Value.Level == 0 && SpellNames.Get((byte)id) != "");
        var list = new SpellList();
        list.AddScrollLine(special);
        Assert.False(list.Rows[0].Heading);
        Assert.Single(list.Rows);
    }

    private static BaseItemTable Table()
    {
        var items = Enumerable.Repeat(new BaseItem(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), 41).ToArray();
        items[39] = items[39] with { Slot = 12 };
        return new BaseItemTable(items);
    }

    private static Item Scroll(byte mask, byte count, params (byte Spell, bool Pending)[] spells) =>
        ResistanceEffectTests.Held(39).With(_w => {
            _w.UnidentifiedMask = mask;
            _w.NameIds = [count, 0, 0];
            _w.ScrollSpells = [.. spells.Select(s => new ScrollSpell(s.Spell, s.Pending)), .. Enumerable.Repeat(new ScrollSpell(0, false), 3 - spells.Length)];
         });

    private static DeathKnightsCharacter Reader(sbyte[] levels, byte robe, IReadOnlyList<Effect>? effects = null, params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return character.With(_w => {
            _w.Identity = character.Identity.With(_w => { _w.RobeOrder = robe; });
            _w.Progression = character.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Items = items;
            _w.Effects = effects ?? [];
            _w.Spells = null;
         });
    }

    private static readonly sbyte[] Mage = [0, 0, 0, 0, 0, 3, 0, 0];

    [Fact]
    public void AScrollOfTheCharactersRobeOrderIsReadUnderReadMagic()
    {
        var a = Spell(1, 3);
        var b = Spell(2, 3);
        var character = Reader(Mage, 1, [new Effect(16, 10, 0, 0)], Scroll(0x21, 102, (a, false), (b, true)));

        var list = new SpellList();
        ScrollRules.AddAllScrollSpells(character, false, Table(), list);
        var result = character;

        Assert.Equal(0x20, result.Items[0].UnidentifiedMask); // low bits cleared by Read Magic
        Assert.Equal(["1st Level", "  " + Name(a)], list.Rows.Take(2).Select(r => r.Name));
        Assert.Contains(" *" + Name(b), list.Rows.Select(r => r.Name));
        Assert.Equal([0, 0], list.EntryScrolls);
    }

    [Fact]
    public void AnUnreadScrollOrAnotherRobeOrderAddsNothing()
    {
        var a = Spell(1, 3);
        var scroll = Scroll(0x21, 102, (a, false));
        var list = new SpellList();

        ScrollRules.AddAllScrollSpells(Reader(Mage, 1, null, scroll), false, Table(), list);
        Assert.Empty(list.Rows); // still unidentified, no Read Magic

        ScrollRules.AddAllScrollSpells(Reader(Mage, 2, [new Effect(16, 10, 0, 0)], scroll), false, Table(), list);
        Assert.Empty(list.Rows); // mask 0x20 is for order 1; order 2 wants 0x10
    }

    [Fact]
    public void AClericIdentifiesAPriestScrollWithoutReadMagic()
    {
        var a = Spell(1, 0);
        var character = Reader([3, 0, 0, 0, 0, 0, 0, 0], 1, null, Scroll(0x27, 102, (a, false)));

        var list = new SpellList();
        ScrollRules.AddScrollSpells(character, 0, false, Table(), list);
        var result = character;

        Assert.Equal(0x20, result.Items[0].UnidentifiedMask);
        Assert.Equal(2, list.Rows.Count);
    }

    [Fact]
    public void MarkedOnlyTakesTheMarkedEntries()
    {
        var a = Spell(1, 3);
        var b = Spell(2, 3);
        var character = Reader(Mage, 1, [new Effect(16, 10, 0, 0)], Scroll(0x20, 102, (a, false), (b, true)));

        var list = new SpellList();
        ScrollRules.AddAllScrollSpells(character, true, Table(), list);

        Assert.Equal(["2nd Level", " *" + Name(b)], list.Rows.Select(r => r.Name));
    }

    [Fact]
    public void RemovingASpellClearsTheLastMatchAndCountsTheScrollDown()
    {
        var a = Spell(1, 3);
        var b = Spell(2, 3);
        var scroll = Scroll(0, 102, (a, false), (b, false), ((byte)a, true));
        var owner = Reader(Mage, 0, null, scroll);

        ScrollRules.RemoveSpellFromScroll(owner, scroll, (byte)(a | 0x80));
        var result = owner;

        var left = Assert.Single(result.Items);
        Assert.Equal(101, left.NameIds[0]);
        Assert.Equal(a, left.ScrollSpells![0].Spell); // the first match stays; the last (index 2) went
        Assert.Equal(0, left.ScrollSpells![2].Spell);
    }

    [Fact]
    public void TheScrollGoesWhenTheCountFallsBelowOneHundred()
    {
        var a = Spell(1, 3);
        var scroll = Scroll(0, 100, (a, false));
        var other = ResistanceEffectTests.Held(3);
        var owner = Reader(Mage, 0, null, other, scroll);

        ScrollRules.RemoveSpellFromScroll(owner, scroll, a);
        var result = owner;

        Assert.Equal([other], result.Items);
    }

    [Fact]
    public void RemovingASpellTheScrollLacksChangesNothing()
    {
        var a = Spell(1, 3);
        var scroll = Scroll(0, 102, (a, false));
        var owner = Reader(Mage, 0, null, scroll);

        ScrollRules.RemoveSpellFromScroll(owner, scroll, Spell(2, 3));
        Assert.Equal([scroll], owner.Items);
    }

    private static DeathKnightsCharacter Caster(params byte[] memorized)
    {
        var character = Reader([3, 0, 0, 0, 0, 0, 0, 0], 0);
        var slots = new IReadOnlyList<byte>[] { new byte[8], new byte[8], new byte[8], new byte[8] };
        return character.With(_w => {
            _w.Spells = new SpellBlock(memorized.Select((s, i) => new MemorizedSpell(i, (byte)(s & 0x7F), s > 0x7F)).ToArray(), new byte[SpellBlock.SpellCount], slots);
         });
    }

    [Fact]
    public void AMemorizedListHasHeadingsAndRows()
    {
        var one = Spell(1, 0);
        var two = Spell(2, 0);

        var (list, _) = SpellRules.GenerateSpellList(Caster(two, one, one), SpellRules.ListMode.Memorized, false, Table());

        Assert.NotNull(list);
        Assert.Equal(
            ["1st Level", "  " + Name(one) + " (2)", "2nd Level", "  " + Name(two)],
            list!.Rows.Select(r => r.Name));
    }

    [Fact]
    public void NothingToListGivesNoList()
    {
        Assert.Null(SpellRules.GenerateSpellList(Caster(), SpellRules.ListMode.Memorized, false, Table()).List);
        Assert.Null(SpellRules.GenerateSpellList(Reader(Mage, 0), SpellRules.ListMode.Memorized, false, Table()).List);
    }

    [Fact]
    public void TheScrollListsWorkForACharacterWithNoSpellBook()
    {
        var a = Spell(1, 3);
        var character = Reader(Mage, 1, [new Effect(16, 10, 0, 0)], Scroll(0x20, 102, (a, false)));

        var all = SpellRules.GenerateSpellList(character, SpellRules.ListMode.AllScrolls, false, Table());
        var current = SpellRules.GenerateSpellList(character, SpellRules.ListMode.CurrentScroll, false, Table(), 0);
        var marked = SpellRules.GenerateSpellList(character, SpellRules.ListMode.MarkedScrolls, false, Table());

        Assert.Equal(2, all.List!.Rows.Count);
        Assert.Equal(2, current.List!.Rows.Count);
        Assert.Null(marked.List); // spell block missing: mode 6 leaves at once
    }

    private static (SpellCaster Caster, RoundCreature Target) Curse(Func<RoundCreature, RoundCreature> prepare)
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var target = prepare(ResistanceEffectTests.Creature(0, 6));
        var engine = ResistanceEffectTests.Engine(false, 1, self, target);
        engine.State.CurrentCreature = self;
        engine.State.SpellTargets.Add(target);
        return (new SpellCaster(engine, (_, _) => true, _ => false), target);
    }

    private sealed class Recorded : ICombatMessages
    {
        public List<string> Texts { get; } = [];

        public void CreatureMessage(RoundCreature creature, string text, bool pause) => Texts.Add(text);

        public void NameAnimation(RoundCreature creature, bool effect, string text) => Texts.Add(text);

        public void SpellLine(string text)
        {
        }
    }

    // magic.pas:1845-1846 and 1863-1864: the curse effect gives "is uncursed" (after the engine's own removal message), an item "has an
    // item un-cursed".
    [Fact]
    public void RemoveCurseReportsWhatItLifted()
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var cursedItem = ResistanceEffectTests.Creature(0, 6);
        cursedItem.Character = cursedItem.Character.With(_w => { _w.Items = [ResistanceEffectTests.Held(1).With(_w => { _w.Cursed = true; })]; });
        var engine = ResistanceEffectTests.Engine(false, 1, self, cursedItem);
        var recorded = new Recorded();
        engine.Messages = recorded;
        engine.State.SpellTargets.Add(cursedItem);
        Assert.True(new SpellCaster(engine, (_, _) => true, _ => false).SpellRemoveCurse());
        Assert.Equal(["has an item un-cursed"], recorded.Texts);
    }

    // magic.pas:2875 and 2936: spells 43 and 89 both run SpellRemoveCurse when cast.
    [Theory]
    [InlineData(43)]
    [InlineData(89)]
    public void CastingRemoveCurseRunsItsHandler(byte spell)
    {
        var (caster, target) = Curse(t => { t.Character = t.Character.With(_w => { _w.Effects = [new Effect(36, 5, 0, 0)]; }); return t; });
        caster.InitSpellFns();

        caster.CastSpell(spell, false, true, () => true, () => false, () => { }, () => false);

        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void RemoveCurseLiftsBestowCurseFirst()
    {
        var (caster, target) = Curse(t => { t.Character = t.Character.With(_w => { _w.Effects = [new Effect(36, 5, 0, 0)]; }); return t; });

        Assert.True(caster.SpellRemoveCurse());
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void RemoveCurseUnequipsTheFirstCursedItemOnly()
    {
        var (caster, target) = Curse(t =>
        {
            t.Character = t.Character.With(_w => {
                _w.Items = [ResistanceEffectTests.Held(1), ResistanceEffectTests.Held(2).With(_w => { _w.Cursed = true; }), ResistanceEffectTests.Held(3).With(_w => { _w.Cursed = true; })];
             });
            return t;
        });

        Assert.True(caster.SpellRemoveCurse());

        Assert.Equal([true, false, true], target.Character.Items.Select(i => i.Equipped));
        Assert.True(target.Character.Items[1].Cursed); // only un-equipped, as in the source
    }

    [Fact]
    public void RemoveCurseWithNothingToLiftDoesNothing()
    {
        var (caster, _) = Curse(t => t);
        Assert.False(caster.SpellRemoveCurse());
    }
}
