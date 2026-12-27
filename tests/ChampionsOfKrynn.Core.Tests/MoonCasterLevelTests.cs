using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// charhlp.pas:1501-1508: a robed mage's caster level follows its order's moon.
/// </summary>
public sealed class MoonCasterLevelTests
{
    private static readonly SpellDefinition MageSpell = new(new(SpellKind.BlessCleric), 1, 3);

    [Theory]
    [InlineData(0, 6, 5)]
    [InlineData(1, 6, 6)]
    [InlineData(2, 6, 7)]
    [InlineData(2, 5, 5)]
    [InlineData(3, 6, 6)]
    public void RobedMageCastsAtTheMoonsLevel(byte phase, sbyte mageLevel, int expected)
    {
        var moon = new InMemoryKrynnWorld { MoonPhase = phase };

        Assert.Equal(expected, CasterLevelRules.Calculate(RobedMage(1, mageLevel), MageSpell, moon));
    }

    [Fact]
    public void NoMoonOrNoRobeOrderLeavesTheLevelAlone()
    {
        Assert.Equal(6, CasterLevelRules.Calculate(RobedMage(1, 6), MageSpell));

        var moon = new InMemoryKrynnWorld { MoonPhase = 0 };
        Assert.Equal(6, CasterLevelRules.Calculate(RobedMage(0, 6), MageSpell, moon));
    }

    private static Character RobedMage(byte robeOrder, sbyte mageLevel)
    {
        var character = new Character(
            new(new(1), "Mage", Race.Human, CharacterClass.Fighter, 0, 0) { RobeOrder = robeOrder },
            new(),
            new());
        character.Progression.SetClassLevel(5, mageLevel);
        return character;
    }
}
