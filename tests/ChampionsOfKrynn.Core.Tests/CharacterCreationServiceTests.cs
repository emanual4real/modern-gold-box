using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterCreationServiceTests
{
    [Fact]
    public void NewCharacterStartsWithTenBaseArmorClass()
    {
        var character = new CharacterCreationService().Create(
            HumanFighter(),
            new FixedRandom(3));

        Assert.Equal(10, character.Progression.BaseArmorClass);
    }

    [Fact]
    public void CreatesDeterministicHumanFighterState()
    {
        var character = new CharacterCreationService().Create(
            new(
                new(1),
                "Created",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0,
                0),
            new FixedRandom(3));

        Assert.Equal(2, character.Appearance.IconSize);
        Assert.Equal(18, character.Identity.Age);
        Assert.Equal(2, character.Progression.ClassLevels[2]);
        Assert.Equal(2001, character.Progression.Experience);
        Assert.Equal(10, character.Abilities[Ability.Strength].Current);
        Assert.Equal(12, character.Progression.MovementBase);
        // chargen.pas:749,774-776: Fighter 5d4 of threes is 15, plus 20 percent.
        Assert.Equal(18, character.Money.Steel);
        Assert.Equal(6, character.Progression.RolledHitPoints);
        Assert.Equal(6, character.MaximumHitPoints);
        Assert.Equal(6, character.CurrentHitPoints);
        Assert.Equal(24, character.Appearance.IconBody);
        Assert.True(character.Progression.UsesStrength);
        Assert.NotEqual(0, character.Runtime.ClassMask);
        foreach (var ability in Enum.GetValues<Ability>())
        {
            Assert.Equal(
                character.Abilities[ability].Current,
                character.Abilities[ability].Base);
        }
        Assert.Equal(
            character.Progression.ExceptionalStrength,
            character.Progression.BaseExceptionalStrength);
    }

    // chargen.pas:306 draws Random(256) for the creature ID before the age,
    // ability, money, and hit-point rolls.
    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void DrawsCreatureIdBeforeEveryOtherRoll(int creatureId)
    {
        var random = new FixedRandom(3, creatureId);

        var character = new CharacterCreationService().Create(
            HumanFighter(),
            random);

        Assert.Equal((0, 255), random.FirstRange);
        Assert.Equal(creatureId, character.Identity.CreatureId);
        Assert.Equal(18, character.Identity.Age);
    }

    // chargen.pas:610-808: a reroll returns each class to level one, rolls
    // abilities, money, and hit points again, and trains back up. The
    // creature ID (line 306), age (line 588), and experience are kept.
    [Fact]
    public void RerollReplacesRolledStateAndKeepsIdentity()
    {
        var service = new CharacterCreationService();
        var character = service.Create(
            HumanFighter(),
            new FixedRandom(3));

        service.Reroll(character, new FixedRandom(4));

        Assert.Equal(3, character.Identity.CreatureId);
        Assert.Equal(18, character.Identity.Age);
        Assert.Equal(2001, character.Progression.Experience);
        Assert.Equal(2, character.Progression.ClassLevels[2]);
        // Line 618: three dice of four plus one. Line 679: Wisdom loses one
        // at or below the first age limit.
        Assert.Equal(13, character.Abilities[Ability.Strength].Current);
        Assert.Equal(13, character.Abilities[Ability.Strength].Base);
        Assert.Equal(12, character.Abilities[Ability.Wisdom].Current);
        // Lines 749 and 775: 5d4 of fours is 20, plus 20 percent.
        Assert.Equal(24, character.Money.Steel);
        // Lines 778-780 clear hit points; levels one and two then each add
        // the better of two d10 rolls.
        Assert.Equal(8, character.Progression.RolledHitPoints);
        Assert.Equal(8, character.MaximumHitPoints);
        Assert.Equal(8, character.CurrentHitPoints);
    }

    // chargen.pas:825 adds the knight's equipment once, after the reroll loop.
    [Fact]
    public void RerollKeepsKnightStartingEquipment()
    {
        var service = new CharacterCreationService();
        var character = service.Create(
            new(
                new(2),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0,
                0,
                new(40)),
            new FixedRandom(3));

        service.Reroll(character, new FixedRandom(4));

        Assert.Equal(
            [36, 37, 18],
            character.Inventory.Select(item => item.Type.Value));
    }

    // chargen.pas:433-436 gives a Cleric/Mage 5000 experience, enough for
    // Cleric level 2 (4000, gdconsts.pas:1042) and Mage level 2 (5000,
    // gdconsts.pas:1063). chargen.pas:1798-1801 never advances Druid, which
    // shares the Cleric's mask bit.
    [Fact]
    public void CreatesClericMageWithoutAdvancingDruid()
    {
        var character = new CharacterCreationService().Create(
            new(
                new(1),
                "Created",
                Race.HalfElf,
                CharacterClass.ClericMage,
                0,
                1,
                0),
            new FixedRandom(3));

        Assert.Equal(2, character.Progression.ClassLevels[0]);
        Assert.Equal(0, character.Progression.ClassLevels[1]);
        Assert.Equal(2, character.Progression.ClassLevels[5]);
        Assert.Equal(5000, character.Progression.Experience);
    }

    [Fact]
    public void RejectsRaceClassPairBeforeConsumingRandomness()
    {
        var random = new FixedRandom(3);

        Assert.Throws<ArgumentException>(
            () => new CharacterCreationService().Create(
                new(
                    new(1),
                    "Invalid",
                    Race.MountainDwarf,
                    CharacterClass.Mage,
                    0,
                    0,
                    0),
                random));
        Assert.Equal(0, random.Calls);
    }

    [Fact]
    public void CreatesKnightWithStartingEquipment()
    {
        var character = new CharacterCreationService().Create(
            new(
                new(2),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0,
                0,
                new(40)),
            new FixedRandom(3));

        Assert.Equal(
            [36, 37, 18],
            character.Inventory.Select(item => item.Type.Value));
        Assert.Equal(
            [40, 41, 42],
            character.Inventory
                .OrderBy(item => item.Id.Value)
                .Select(item => item.Id.Value));
        Assert.Equal(3, character.Runtime.ItemCount);
    }

    [Fact]
    public void RequiresItemIdSourceForKnightEquipment()
    {
        Assert.Throws<ArgumentException>(
            () => new CharacterCreationService().Create(
                new(
                    new(2),
                    "Knight",
                    Race.Human,
                    CharacterClass.Knight,
                    0,
                    0,
                    0),
                new FixedRandom(3)));
    }

    private static CharacterCreationRequest HumanFighter() =>
        new(
            new(1),
            "Created",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0,
            0);

    private sealed class FixedRandom(
        int value,
        int? first = null) : IRandom
    {
        public int Calls { get; private set; }

        public (int Minimum, int Maximum) FirstRange { get; private set; }

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            var result = Calls == 0 && first is { } firstValue
                ? firstValue
                : value;
            if (Calls == 0)
            {
                FirstRange = (minimumInclusive, maximumInclusive);
            }

            Calls++;
            Assert.InRange(result, minimumInclusive, maximumInclusive);
            return result;
        }
    }
}
