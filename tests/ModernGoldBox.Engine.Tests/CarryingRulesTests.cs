using ModernGoldBox.Engine;
using Xunit;

namespace ModernGoldBox.Engine.Tests;

// Expectations come from charhlp.pas of both games: ArmorMoveAdjust (CoK 378-390, DKK 380-395), EncumbranceAdjust (CoK
// 436-455, DKK 440-459) and WeightAllowance (CoK 887-906, DKK 922-940).
public sealed class CarryingRulesTests
{
    [Theory]
    [InlineData(12, 0, 0, 12)]
    [InlineData(12, 150, 0, 12)]    // up to 150 the base movement
    [InlineData(12, 151, 0, 9)]
    [InlineData(12, 399, 0, 9)]
    [InlineData(12, 400, 0, 6)]
    [InlineData(12, 400, 1, 9)]     // magic armor adds 3 when that leaves 9 or less: 6 + 3
    [InlineData(12, 399, -1, 12)]   // 9 + 3
    [InlineData(12, 150, 2, 12)]    // a base movement above 9 gets no bonus
    [InlineData(6, 100, 1, 9)]      // a base of 6 does
    [InlineData(9, 100, 1, 12)]     // 9 is still 9 or less
    public void ArmorSlowsByItsWeightAndMagicLightensIt(int baseMovement, int weight, int plus, int expected)
    {
        Assert.Equal(expected, CarryingRules.ArmorMovement((byte)baseMovement, (ushort)weight, (sbyte)plus));
    }

    // Lines 440-459: up to 512 over the allowance changes nothing; then 9, 6 and 3; it never raises the movement.
    [Theory]
    [InlineData(12, 0, 0, 12)]
    [InlineData(12, 512, 0, 12)]
    [InlineData(12, 513, 0, 9)]
    [InlineData(12, 768, 0, 9)]
    [InlineData(12, 769, 0, 6)]
    [InlineData(12, 1024, 0, 6)]
    [InlineData(12, 1025, 0, 3)]
    [InlineData(12, 600, 100, 12)]   // the allowance comes off first: 500 over
    [InlineData(12, 200, 500, 12)]   // below the allowance counts as none
    [InlineData(6, 700, 0, 6)]       // 9 is not lower than 6
    [InlineData(2, 5000, 0, 2)]
    public void TheLoadPastTheAllowanceSlowsInBands(int current, int encumbrance, int allowance, int expected)
    {
        Assert.Equal(expected, CarryingRules.EncumbranceMovement((byte)current, encumbrance, allowance));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, -350)]
    [InlineData(3, -350)]
    [InlineData(4, -250)]
    [InlineData(5, -250)]
    [InlineData(6, -150)]
    [InlineData(7, -150)]
    [InlineData(8, 0)]
    [InlineData(11, 0)]
    [InlineData(12, 100)]
    [InlineData(13, 100)]
    [InlineData(14, 200)]
    [InlineData(15, 200)]
    [InlineData(16, 350)]
    [InlineData(17, 500)]
    [InlineData(21, 1500)]
    [InlineData(22, 2000)]
    [InlineData(26, 6000)]
    [InlineData(27, 7500)]
    [InlineData(28, 9000)]
    [InlineData(30, 15000)]
    [InlineData(31, 0)]
    public void TheAllowanceFollowsTheTranslatedStrength(int strength, int expected)
    {
        Assert.Equal(expected, CarryingRules.WeightAllowance(strength));
    }
}
