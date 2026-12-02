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
        Assert.Equal(90, character.Money.Steel);
        Assert.Equal(3, character.Progression.RolledHitPoints);
        Assert.Equal(3, character.MaximumHitPoints);
        Assert.Equal(3, character.CurrentHitPoints);
        Assert.Equal(24, character.Appearance.IconBody);
        Assert.True(character.Progression.UsesStrength);
        Assert.NotEqual(0, character.Runtime.ClassMask);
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
