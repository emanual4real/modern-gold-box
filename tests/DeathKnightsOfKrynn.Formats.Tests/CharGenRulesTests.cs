using ModernGoldBox.Core.Items;
using Krynn.Core.Knights;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from chargen.pas (DKK): RemoveCreature 1284, SetDefaultIcon 1314, HpMinimum 1613, CreateStartingItems 1833,
// AdvanceKnightOrder 1882, KnightPromotionMenu 1914; saveload.pas LoadChar 551-553.
public sealed class CharGenRulesTests
{
    private static DeathKnightsCharacter Person(string name = "A", params (int Class, sbyte Level)[] levels)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        var set = new sbyte[8];
        foreach (var (cls, level) in levels)
        {
            set[cls] = level;
        }

        return c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Name = name; }); _w.Progression = c.Progression.With(_w => { _w.ClassLevels = set; }); });
    }

    [Fact]
    public void RemovingTheFirstMakesTheNextCurrentAndRemovingOthersTheirPredecessor()
    {
        var party = new List<DeathKnightsCharacter> { Person("A"), Person("B"), Person("C") };
        var (current, size) = CharGenRules.RemoveCreature(party, 1, 3, false);
        Assert.Equal(["A", "C"], party.Select(p => p.Identity.Name));
        Assert.Equal(0, current);
        Assert.Equal(2, size);
        (current, size) = CharGenRules.RemoveCreature(party, 0, size, true);
        Assert.Equal(["C"], party.Select(p => p.Identity.Name));
        Assert.Equal(0, current);
        Assert.Equal(2, size);
        (current, _) = CharGenRules.RemoveCreature(party, 0, size, false);
        Assert.Equal(-1, current);
        Assert.Empty(party);
    }

    [Fact]
    public void RemovingFromTheEndMakesThePredecessorCurrent()
    {
        var party = new List<DeathKnightsCharacter> { Person("A"), Person("B") };
        var (current, _) = CharGenRules.RemoveCreature(party, 1, 2, false);
        Assert.Equal(0, current);
        Assert.Equal("A", party[current].Identity.Name);
    }

    [Theory]
    [InlineData(Race.Kender, 0, 0, 3)]
    [InlineData(Race.Human, 1, 2, 9)]
    [InlineData(Race.Human, 1, 1, 7)]
    [InlineData(Race.Human, 0, 2, 5)]
    [InlineData(Race.Human, 0, 1, 0)]
    public void DefaultIconHeadFollowsRaceGenderAndSize(Race race, int gender, int size, int head)
    {
        var c = Person();
        c = c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Race = race; _w.Gender = (sbyte)gender; }); _w.Appearance = c.Appearance.With(_w => { _w.IconSize = (byte)size; }); });
        CharGenRules.SetDefaultIcon(c);
        Assert.Equal(head, c.Appearance.IconHead);
    }

    [Theory]
    [InlineData(0, 23)]
    [InlineData(4, 1)]
    [InlineData(7, 24)]
    [InlineData(3, 24)]
    [InlineData(2, 24)]
    [InlineData(5, 29)]
    [InlineData(6, 5)]
    public void DefaultIconBodyFollowsClass(int cls, int body)
    {
        var c = Person("A", (cls, 1));
        CharGenRules.SetDefaultIcon(c);
        Assert.Equal(body, c.Appearance.IconBody);
    }

    [Fact]
    public void HpMinimumAveragesLevelsOverClasses()
    {
        var c = Person("A", (2, 4), (5, 2));
        var bonus = ClassCalculator.ClassConHpBonus(c, 2) + ClassCalculator.ClassConHpBonus(c, 5);
        Assert.Equal((6 + bonus) / 2, CharGenRules.HpMinimum(c));
        var ranger = Person("R", (4, 3));
        Assert.Equal((4 + ClassCalculator.ClassConHpBonus(ranger, 4)) / 1, CharGenRules.HpMinimum(ranger));
        Assert.Equal(1, CharGenRules.HpMinimum(Person()));
    }

    private static Func<int, Item?> Templates(params int[] kinds) =>
        kind => kinds.Contains(kind) ? new Item("", (byte)kind, [(byte)kind, 0, 0], 0, 0, false, 0xFF, false, 1, 0, 1, 0, 0, 0, null) : null;

    [Fact]
    public void StartingItemsGoToTheFrontAndAreReadiedExceptKind91()
    {
        var c = Person("T", (6, 1));
        CharGenRules.CreateStartingItems(c, Templates(85, 86, 91, 28), ResistanceEffectTests.Table(), 0);
        // Thief: 85, 86, 91, 28, each in front of the earlier ones.
        Assert.Equal([28, 91, 86, 85], c.Items.Select(i => (int)i.Type));
        Assert.True(c.Items.Where(i => i.Type != 91).All(i => i.Equipped));
        Assert.False(c.Items.Single(i => i.Type == 91).Equipped);
        Assert.All(c.Items, i => Assert.Equal(0xF8, i.UnidentifiedMask));
        Assert.Equal(3, c.ItemCount);
    }

    [Fact]
    public void AClericThiefTakesTheClericsFirstItemAndMissingTemplatesAreSkipped()
    {
        var c = Person("T", (6, 1), (0, 1));
        CharGenRules.CreateStartingItems(c, Templates(44, 86), ResistanceEffectTests.Table(), 0);
        Assert.Equal([86, 44], c.Items.Select(i => (int)i.Type));
    }

    [Theory]
    [InlineData(7, 1)]
    [InlineData(2, 2)]
    [InlineData(0, 4)]
    [InlineData(5, 5)]
    public void StartingItemClassFollowsTheClass(int cls, int itemClass)
    {
        var c = Person("X", (cls, 1));
        var asked = new List<int>();
        CharGenRules.CreateStartingItems(c, k => { asked.Add(k); return null; }, ResistanceEffectTests.Table(), 0);
        Assert.Equal(CharGenRules.StartingItems[itemClass - 1].Where(k => k != 0).Select(k => (int)k), asked);
    }

    private static DeathKnightsCharacter KnightOf(byte order, sbyte level, int experience, byte stat = 18)
    {
        var c = Person("K", (7, level));
        return c.With(_w => {
            _w.Identity = c.Identity.With(_w => { _w.KnightOrder = order; });
            _w.Progression = c.Progression.With(_w => { _w.Experience = experience; });
            _w.Abilities = [.. Enumerable.Repeat(new AbilityScore(stat, stat), 6)];
            _w.Spells = new SpellBlock([], new byte[114], [.. Enumerable.Range(0, 4).Select(_ => new byte[8])]);
         });
    }

    [Fact]
    public void PetitionChecksLevelExperienceAndStats()
    {
        Assert.Equal(KnightPetition.Unavailable, CharGenRules.Petition(Person("A", (2, 5))));
        Assert.Equal(KnightPetition.Unavailable, CharGenRules.Petition(KnightOf(3, 9, 9999999)));
        Assert.Equal(KnightPetition.TooInexperienced, CharGenRules.Petition(KnightOf(1, 2, 9999999)));
        Assert.Equal(KnightPetition.TooInexperienced, CharGenRules.Petition(KnightOf(1, 3, 0)));
        Assert.Equal(KnightPetition.DoesNotQualify, CharGenRules.Petition(KnightOf(1, 3, 9999999, stat: 3)));
        Assert.Equal(KnightPetition.MayBecome, CharGenRules.Petition(KnightOf(1, 3, 9999999)));
        Assert.Equal(KnightPetition.TooInexperienced, CharGenRules.Petition(KnightOf(2, 3, 9999999)));
        Assert.Equal(KnightPetition.MayBecome, CharGenRules.Petition(KnightOf(2, 4, 9999999)));
    }

    // chargen.pas:1945 and 1964: experience[3] and experience[4] of rows 4 and 5, in an array that starts at level 2.
    [Theory]
    [InlineData(1, 3, 11999, KnightPetition.TooInexperienced)]
    [InlineData(1, 3, 12000, KnightPetition.MayBecome)]
    [InlineData(2, 4, 26999, KnightPetition.TooInexperienced)]
    [InlineData(2, 4, 27000, KnightPetition.MayBecome)]
    public void PetitionNeedsTheExperienceOfTheMinimumLevel(byte order, sbyte level, int experience, KnightPetition expected)
        => Assert.Equal(expected, CharGenRules.Petition(KnightOf(order, level, experience)));

    // chargen.pas:1894: the level is lost when experience[oldLevel] is more than the knight has.
    [Theory]
    [InlineData(23999, 3)]
    [InlineData(24000, 4)]
    public void AdvancingKeepsTheLevelItsExperienceStillReaches(int experience, int level)
    {
        var knight = KnightOf(1, 4, experience);
        CharGenRules.AdvanceKnightOrder(knight, ResistanceEffectTests.Table());
        Assert.Equal(level, knight.Progression.ClassLevels[7]);
    }

    [Fact]
    public void AdvancingMovesTheOrderAndKeepsTheLevelWhenTheExperienceReachesIt()
    {
        var knight = KnightOf(1, 4, 9999999);
        CharGenRules.AdvanceKnightOrder(knight, ResistanceEffectTests.Table());
        var advanced = knight;
        Assert.Equal(2, advanced.Identity.KnightOrder);
        Assert.Equal(4, advanced.Progression.ClassLevels[7]);
    }

    [Fact]
    public void AdvancingTakesALevelAndItsHitPointsWhenTheExperienceFallsShort()
    {
        var knight = KnightOf(1, 4, 0);
        knight = knight.With(_w => { _w.HitPoints = knight.HitPoints.With(_w => { _w.BaseMaximum = 50; _w.Maximum = 50; _w.Current = 50; }); });
        CharGenRules.AdvanceKnightOrder(knight, ResistanceEffectTests.Table());
        var advanced = knight;
        Assert.Equal(3, advanced.Progression.ClassLevels[7]);
        Assert.Equal(50 - 50 / 5, advanced.HitPoints.BaseMaximum);
        Assert.True(advanced.HitPoints.Current <= advanced.HitPoints.Maximum);
        Assert.Equal(2, advanced.Identity.KnightOrder);
    }

    [Fact]
    public void ALevelAboveNineLosesTwoHitPoints()
    {
        var knight = KnightOf(1, 10, 0);
        knight = knight.With(_w => { _w.HitPoints = knight.HitPoints.With(_w => { _w.BaseMaximum = 80; _w.Maximum = 80; _w.Current = 80; }); });
        CharGenRules.AdvanceKnightOrder(knight, ResistanceEffectTests.Table());
        var advanced = knight;
        Assert.Equal(78, advanced.HitPoints.BaseMaximum);
        Assert.Equal(78, advanced.HitPoints.Maximum);
    }

    [Fact]
    public void TheImportWorksTheDerivedValuesOutWhenGivenAnItemTable()
    {
        var plain = new ChampionsCharacterImporter().ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        var worked = new ChampionsCharacterImporter(ResistanceEffectTests.Table()).ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        Assert.Equal(plain.Identity.Name, worked.Identity.Name);
        // RecalcClassStats works the class mask and highest level out from the class levels.
        Assert.Equal(worked.Progression.ClassLevels.Max(l => (int)l), worked.Progression.HighestLevel);
    }

    [Fact]
    public void TheImportRunsRecalcAbilityForStrength()
    {
        // saveload.pas (DKK) 552: with no item or effect on Strength, its current value is its base.
        var worked = new ChampionsCharacterImporter(ResistanceEffectTests.Table()).ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        Assert.Equal(worked.Abilities[0].Base, worked.Abilities[0].Current);
    }
}
