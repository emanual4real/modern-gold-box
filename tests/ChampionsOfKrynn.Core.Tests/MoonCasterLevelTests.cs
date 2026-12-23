using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// charhlp.pas:1501-1508: a robed mage's caster level follows its order's moon. The world is
/// process-wide, as GDVars.zone0 is, so these tests run alone.
/// </summary>
[CollectionDefinition(nameof(MoonCasterLevelTests), DisableParallelization = true)]
public sealed class MoonCollection;

[Collection(nameof(MoonCasterLevelTests))]
public sealed class MoonCasterLevelTests : IDisposable
{
    private static readonly SpellDefinition MageSpell = new(new(SpellKind.BlessCleric), 1, 3);

    public void Dispose() => CasterLevelRules.MoonSource = null;

    [Theory]
    [InlineData(0, 6, 5)]
    [InlineData(1, 6, 6)]
    [InlineData(2, 6, 7)]
    [InlineData(2, 5, 5)]
    [InlineData(3, 6, 6)]
    public void RobedMageCastsAtTheMoonsLevel(byte phase, sbyte mageLevel, int expected)
    {
        CasterLevelRules.MoonSource = new InMemoryKrynnWorld { MoonPhase = phase };

        Assert.Equal(expected, CasterLevelRules.Calculate(RobedMage(1, mageLevel), MageSpell));
    }

    [Fact]
    public void NoWorldOrNoRobeOrderLeavesTheLevelAlone()
    {
        Assert.Equal(6, CasterLevelRules.Calculate(RobedMage(1, 6), MageSpell));

        CasterLevelRules.MoonSource = new InMemoryKrynnWorld { MoonPhase = 0 };
        Assert.Equal(6, CasterLevelRules.Calculate(RobedMage(0, 6), MageSpell));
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
