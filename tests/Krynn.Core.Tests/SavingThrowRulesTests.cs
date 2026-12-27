using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;

namespace Krynn.Core.Tests;

public sealed class SavingThrowRulesTests
{
    private sealed class Subject(byte save, sbyte bonus = 0, byte robe = 0, bool mage = false) : ISavingThrower
    {
        public sbyte SaveBonus => bonus;
        public byte RobeOrder => robe;
        public bool HasMageLevels => mage;
        public byte SaveValue(int saveType) => save;
    }

    private static IRobeMoonSource Moon(byte phase) => new FuncRobeMoonSource(_ => phase);

    [Fact]
    public void ANaturalOneFailsAndATwentySucceeds()
    {
        Assert.False(SavingThrowRules.Resolve(new Subject(0), 1, 0, 0, null).Saved);
        Assert.True(SavingThrowRules.Resolve(new Subject(255), 20, 0, 0, null).Saved);
    }

    [Fact]
    public void TheRollPlusBonusAndModifierMustReachTheSave()
    {
        var subject = new Subject(12, bonus: 2);

        Assert.True(SavingThrowRules.Resolve(subject, 9, 0, 1, null).Saved);
        Assert.False(SavingThrowRules.Resolve(subject, 8, 0, 1, null).Saved);
    }

    [Theory]
    [InlineData(0, 11, false)]
    [InlineData(1, 11, true)]
    [InlineData(2, 10, true)]
    [InlineData(2, 9, false)]
    public void ARobedMagesModifierFollowsItsMoon(byte phase, int roll, bool saved)
    {
        var mage = new Subject(11, robe: 1, mage: true);

        Assert.Equal(saved, SavingThrowRules.Resolve(mage, roll, 0, 0, Moon(phase)).Saved);
    }

    [Fact]
    public void TheMoonDoesNotTouchAnUnrobedOrNonMageCreature()
    {
        Assert.True(SavingThrowRules.Resolve(new Subject(10, robe: 0, mage: true), 10, 0, 0, Moon(0)).Saved);
        Assert.True(SavingThrowRules.Resolve(new Subject(10, robe: 1, mage: false), 10, 0, 0, Moon(0)).Saved);
    }

    [Fact]
    public void ConditionEffectsChangeTheTotal()
    {
        var result = SavingThrowRules.Resolve(new Subject(15), 5, 0, 0, null, total => (byte)(total + 10));

        Assert.True(result.Saved);
        Assert.Equal(15, result.AdjustedRoll);
    }

    [Fact]
    public void ABonusBelowZeroThatOutweighsTheRollWrapsAndPasses()
    {
        Assert.True(SavingThrowRules.Resolve(new Subject(10, bonus: -10), 5, 0, 0, null).Saved);
    }
}
