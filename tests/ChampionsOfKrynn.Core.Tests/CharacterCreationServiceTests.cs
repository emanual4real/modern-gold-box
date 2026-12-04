using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterCreationServiceTests
{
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

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Calls { get; private set; }

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Calls++;
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
