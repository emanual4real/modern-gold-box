using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellKnown 403-, ClassCanCastSpell 412-, GenerateSpellList 775-, CalcSpellRange 871-, CalcSpellDuration 888-;
// spells 1 (cleric class 0), 2 (druid, 1), 10 (mage, 3) and the first deity gift found by the table.
public sealed class SpellRulesTests
{
    private const byte Armor = 3;

    private static BaseItemTable Table()
    {
        var items = Enumerable.Repeat(new BaseItem(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), 10).ToArray();
        items[Armor] = items[Armor] with { Slot = 2 };
        return new BaseItemTable(items);
    }

    private static byte FirstSpell(sbyte castClass) =>
        (byte)Enumerable.Range(1, SpellTable.Count).First(id => SpellTable.Get((byte)id)!.Value.CastClass == castClass);

    private static DeathKnightsCharacter Caster(sbyte[] levels, byte intelligence = 12, byte wisdom = 12, Race race = Race.Human,
        byte[]? memorizedSlots = null, params Item[] items)
    {
        var baseCharacter = CombatRollsTests.Character(saves: 10);
        var abilities = baseCharacter.Abilities.ToArray();
        abilities[1] = new AbilityScore(intelligence, intelligence);
        abilities[2] = new AbilityScore(wisdom, wisdom);
        var memorized = (memorizedSlots ?? []).Select((spell, slot) => new MemorizedSpell(slot, (byte)(spell & 0x7F), spell > 0x7F)).ToArray();
        var slots = new IReadOnlyList<byte>[] { new byte[8], new byte[8], new byte[8], new byte[8] };
        return baseCharacter.With(_w => {
            _w.Abilities = abilities;
            _w.Identity = baseCharacter.Identity.With(_w => { _w.Race = race; });
            _w.Progression = baseCharacter.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Spells = new SpellBlock(memorized, new byte[SpellBlock.SpellCount], slots);
            _w.Items = items;
         });
    }

    private static readonly sbyte[] Cleric = [3, 0, 0, 0, 0, 0, 0, 0];
    private static readonly sbyte[] Mage = [0, 0, 0, 0, 0, 3, 0, 0];

    [Fact]
    public void ClericSpellsNeedWisdomAndAClericOrHighKnightOrPaladin()
    {
        var cleric = FirstSpell(0);
        Assert.True(SpellRules.ClassCanCastSpell(Caster(Cleric), cleric, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Cleric, wisdom: 8), cleric, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Mage), cleric, false, Table()));
        Assert.True(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 0, 0, 0, 6]), cleric, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 0, 0, 0, 5]), cleric, false, Table()));
        Assert.True(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 9, 0, 0, 0, 0]), (byte)(cleric | 0x80), false, Table())); // bit 7 ignored
        Assert.True(SpellRules.ClassCanCastSpell(Caster(Cleric), FirstSpell(2), false, Table()));
    }

    [Fact]
    public void DruidSpellsNeedARangerAboveSeven()
    {
        var druid = FirstSpell(1);
        Assert.True(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 8, 0, 0, 0]), druid, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 7, 0, 0, 0]), druid, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Cleric), druid, false, Table()));
    }

    [Fact]
    public void MageSpellsNeedIntelligenceAndABodyArmorFreeHumanInCombat()
    {
        var mage = FirstSpell(3);
        var armor = ResistanceEffectTests.Held(Armor);
        Assert.True(SpellRules.ClassCanCastSpell(Caster(Mage), mage, true, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Mage, intelligence: 8), mage, true, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Mage, items: armor), mage, true, Table()));
        Assert.True(SpellRules.ClassCanCastSpell(Caster(Mage, items: armor), mage, false, Table()));
        Assert.True(SpellRules.ClassCanCastSpell(Caster(Mage, race: Race.HalfElf, items: armor), mage, true, Table()));
        Assert.True(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 9, 0, 0, 0], items: armor), mage, true, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster([0, 0, 0, 0, 8, 0, 0, 0]), mage, true, Table()));
    }

    [Fact]
    public void ClassFourAndUnknownSpellsCannotBeCast()
    {
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Cleric), 0, false, Table()));
        Assert.False(SpellRules.ClassCanCastSpell(Caster(Cleric), 200, false, Table()));
        if (Enumerable.Range(1, SpellTable.Count).Any(id => SpellTable.Get((byte)id)!.Value.CastClass == 4))
        {
            Assert.False(SpellRules.ClassCanCastSpell(Caster([9, 9, 9, 9, 9, 9, 9, 9]), FirstSpell(4), false, Table()));
        }
    }

    [Fact]
    public void SpellKnownFindsOnlyDeityGiftsAndSkipsTheFirstSlot()
    {
        var gift = FirstSpell(2);
        var plain = FirstSpell(0);
        Assert.True(SpellRules.SpellKnown(Caster(Cleric, memorizedSlots: [0, gift]), gift));
        Assert.True(SpellRules.SpellKnown(Caster(Cleric, memorizedSlots: [0, (byte)(gift | 0x80)]), (byte)(gift | 0x80)));
        Assert.False(SpellRules.SpellKnown(Caster(Cleric, memorizedSlots: [gift]), gift)); // slot 0 is not searched
        Assert.False(SpellRules.SpellKnown(Caster(Cleric, memorizedSlots: [0, plain]), plain)); // not a gift
        Assert.False(SpellRules.SpellKnown(Caster(Cleric).With(_w => { _w.Spells = null; }), gift));
    }

    [Fact]
    public void RangeIsBasePlusPerLevelAndAnItemCastsAtSix()
    {
        var spell = (byte)Enumerable.Range(1, SpellTable.Count).First(id => SpellTable.Get((byte)id)!.Value is { Range: > 0, RangePerLevel: > 0 });
        var info = SpellTable.Get(spell)!.Value;
        Assert.Equal((byte)(info.Range + info.RangePerLevel * 4), SpellRules.CalcSpellRange(spell, 4, false));
        Assert.Equal((byte)(info.Range + info.RangePerLevel * 6), SpellRules.CalcSpellRange(spell, 4, true));
    }

    [Fact]
    public void ARangelessSpellWithTargetingGetsOneAndTwoFiftyFiveBecomesOne()
    {
        var spell = (byte)Enumerable.Range(1, SpellTable.Count).First(id => SpellTable.Get((byte)id)!.Value is { Range: 0, RangePerLevel: 0, Targeting: > 0 });
        Assert.Equal(1, SpellRules.CalcSpellRange(spell, 5, false));
        var perLevel = (byte)Enumerable.Range(1, SpellTable.Count).First(id => SpellTable.Get((byte)id)!.Value is { Range: 0, RangePerLevel: > 0 });
        var step = SpellTable.Get(perLevel)!.Value.RangePerLevel;
        var level = (byte)(255 / step);
        if (step * level == 255) Assert.Equal(1, SpellRules.CalcSpellRange(perLevel, level, false));
        Assert.Equal(0, SpellRules.CalcSpellRange(0, 5, false));
    }

    [Fact]
    public void DurationFollowsTheTableExceptForTheRolledSpells()
    {
        Assert.Equal(3780, SpellRules.CalcSpellDuration(26, 3, (_, _) => 1));
        Assert.Equal(17, SpellRules.CalcSpellDuration(57, 3, (n, s) => (n, s) == ((byte)5, (byte)4) ? (byte)17 : (byte)0));
        Assert.Equal(17, SpellRules.CalcSpellDuration(61, 3, (n, s) => (n, s) == ((byte)5, (byte)4) ? (byte)17 : (byte)0));
        Assert.Equal(70, SpellRules.CalcSpellDuration(59, 3, (n, s) => (n, s) == ((byte)1, (byte)4) ? (byte)3 : (byte)0));
        var plain = (byte)Enumerable.Range(1, SpellTable.Count).First(id => id is not (26 or 57 or 59 or 61) && SpellTable.Get((byte)id)!.Value is { DurationPerLevel: > 0 });
        var info = SpellTable.Get(plain)!.Value;
        Assert.Equal(info.DurationPerLevel * 5 + info.Duration, SpellRules.CalcSpellDuration(plain, 5, (_, _) => 0));
    }

    [Fact]
    public void MemorizedAndPendingListsSplitOnBitSeven()
    {
        var a = FirstSpell(0);
        var b = (byte)Enumerable.Range(1, SpellTable.Count).First(id => id != a && SpellTable.Get((byte)id)!.Value.CastClass == 0);
        var druid = FirstSpell(1);
        var caster = Caster(Cleric, memorizedSlots: [a, (byte)(b | 0x80), druid]);

        Assert.Equal([a], SpellRules.SelectSpells(caster, SpellRules.ListMode.Memorized, false, Table()));
        Assert.Equal([(byte)(b | 0x80)], SpellRules.SelectSpells(caster, SpellRules.ListMode.Pending, false, Table()));
    }

    [Fact]
    public void KnownListSkipsGiftsAlreadyMemorized()
    {
        var gift = FirstSpell(2);
        var cleric = FirstSpell(0);
        var caster = Caster(Cleric, memorizedSlots: [0, gift]);
        var known = caster.Spells!.Known.ToArray();
        known[gift - 1] = 1;
        known[cleric - 1] = 1;
        caster = caster.With(_w => { _w.Spells = caster.Spells.With(_w => { _w.Known = known; }); });

        Assert.Equal([cleric], SpellRules.SelectSpells(caster, SpellRules.ListMode.Known, false, Table()));
    }

    [Fact]
    public void LearnableListFollowsTheRobeAndTheMageSlots()
    {
        var caster = Caster(Mage);
        var slots = caster.Spells!.Slots.Select(row => row.ToArray()).ToArray();
        slots[3][0] = 1; // level 1 slot
        var known = new byte[SpellBlock.SpellCount];
        var white = ClassTables.SpellsByLevel[1][0].TakeWhile(s => s != 0).ToArray();
        var other = ClassTables.SpellsByLevel[2][0].TakeWhile(s => s != 0).ToArray();
        known[white[0] - 1] = 1;
        var robed = caster.With(_w => { _w.Spells = caster.Spells.With(_w => { _w.Slots = slots; _w.Known = known; }); _w.Identity = caster.Identity.With(_w => { _w.RobeOrder = 1; }); });

        Assert.Equal(white.Skip(1), SpellRules.SelectSpells(robed, SpellRules.ListMode.Learnable, false, Table()));
        var plain = robed.With(_w => { _w.Identity = robed.Identity.With(_w => { _w.RobeOrder = 0; }); });
        Assert.Equal(other.Where(s => s != white[0] || true).Where(s => plain.Spells!.Known[s - 1] == 0),
            SpellRules.SelectSpells(plain, SpellRules.ListMode.Learnable, false, Table()));
    }

    [Fact]
    public void NoSpellBlockGivesNoList() =>
        Assert.Empty(SpellRules.SelectSpells(Caster(Cleric).With(_w => { _w.Spells = null; }), SpellRules.ListMode.Memorized, false, Table()));
}
