using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using Krynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ScriptAttackTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void AttackerlessRollUsesNaturalOneAndTwentyRules(
        int roll,
        bool expected)
    {
        var defender = Defender();
        defender.Progression = new()
        {
            BaseArmorClass = 10,
        };

        var result = Attack(new FixedRandom(roll), defender, 20);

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
        defender.Progression = new()
        {
            BaseArmorClass = 30,
        };
        defender.AddEffect(new(
            KnownEffectIds.AttackPenaltyTwo,
            0,
            1,
            0));
        var dice = new FixedRandom(12);

        Assert.False(Attack(dice, defender, 18));
        Assert.True(Attack(dice, defender, 19));
    }

    // fxengine.pas:557: AC 10 is stored as 50, so 12 + 38 is not above it
    // and 12 + 39 is.
    [Fact]
    public void AttackerlessRollComparesAgainstTheStoredArmorClass()
    {
        var defender = Defender();
        defender.Progression = new()
        {
            BaseArmorClass = 10,
        };
        var dice = new FixedRandom(12);

        Assert.False(Attack(dice, defender, 38));
        Assert.True(Attack(dice, defender, 39));
    }

    // effhndlr.pas:985-992 EffInvisible: the current character (curChar) loses 4 unless it sees invisible. 12 - 4 + 45 = 53.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void InvisibilityLowersTheRollUnlessTheCurrentCharacterSeesIt(bool sees, bool expected)
    {
        var defender = Defender();
        defender.Progression = new() { BaseArmorClass = 5 };
        defender.AddEffect(new(KnownEffectIds.Invisibility, 0, 1, 0));
        var current = Defender(3);
        if (sees)
        {
            current.AddEffect(new(new(EffectKind.Effect24), 0, 1, 0));
        }

        var rules = new ScriptDamageRules(new Party([current, defender]), new FixedRandom(12));

        Assert.Equal(expected, rules.Attack(defender, current, 45));
    }

    private static bool Attack(IRandom random, Character defender, byte bonus) =>
        new ScriptDamageRules(new Party([defender]), random).Attack(defender, defender, bonus);

    private static Character Defender(int id = 2) =>
        new(new CharacterIdentity(new(id), "Defender", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
