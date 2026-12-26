using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ScriptAttackRollTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void AttackerlessRollUsesNaturalOneAndTwentyRules(
        int roll,
        bool expected)
    {
        var defender = Defender();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 10,
        };

        var result = ScriptAttackRoll.Roll(new FixedRandom(roll), defender, 20);

        Assert.Equal(expected, result);
    }

    // fxengine.pas:548-559 AttackRollNoAttacker: only the defender's
    // condition 16 adjusts the roll; effect 118 is a condition-10 handler
    // (fxengine.pas:419) and does not run. 12 + 18 = 30 is not above 30;
    // 12 + 19 is.
    [Fact]
    public void AttackerlessRollUsesStrictComparisonAndOnlyConditionSixteen()
    {
        var defender = Defender();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 30,
        };
        defender.Character.AddEffect(new(
            KnownEffectIds.AttackPenaltyTwo,
            0,
            1,
            0));
        var dice = new FixedRandom(12);

        Assert.False(ScriptAttackRoll.Roll(dice, defender, 18));
        Assert.True(ScriptAttackRoll.Roll(dice, defender, 19));
    }

    // fxengine.pas:557: AC 10 is stored as 50, so 12 + 38 is not above it
    // and 12 + 39 is.
    [Fact]
    public void AttackerlessRollComparesAgainstTheStoredArmorClass()
    {
        var defender = Defender();
        defender.Character.Progression = new()
        {
            BaseArmorClass = 10,
        };
        var dice = new FixedRandom(12);

        Assert.False(ScriptAttackRoll.Roll(dice, defender, 38));
        Assert.True(ScriptAttackRoll.Roll(dice, defender, 39));
    }

    private static CombatantState Defender()
    {
        var character = new Character(
            new CharacterIdentity(new(2), "Defender", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        return new CombatantState(character, CombatSide.Enemy, new(2, 1), isPartyMember: false);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
