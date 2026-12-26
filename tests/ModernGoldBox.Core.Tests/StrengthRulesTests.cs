using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

// Expectations come from charhlp.pas: TranslatedStrength, StrToHitAdjust, StrDamageAdjust and DexterityArmorAdjustment (CoK 796-885,
// DKK 836-920); above the tables' ends, from the user's decision of 2026-12-26.
public sealed class StrengthRulesTests
{
    [Theory]
    [InlineData(17, 0, 17)]
    [InlineData(18, 0, 18)]
    [InlineData(18, 75, 20)]
    [InlineData(18, 100, 23)]
    [InlineData(19, 0, 24)]
    [InlineData(25, 0, 30)]
    [InlineData(26, 0, 0)]
    [InlineData(18, 101, 0)]
    public void StrengthTranslatesToOneScale(byte strength, byte exceptional, byte expected) =>
        Assert.Equal(expected, StrengthRules.Translated(strength, exceptional));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, -3, -1)]
    [InlineData(16, 0, 1)]
    [InlineData(19, 1, 3)]
    [InlineData(29, 6, 12)]
    [InlineData(30, 7, 14)]
    public void BonusesFollowTheTables(byte translated, int toHit, int damage)
    {
        Assert.Equal(toHit, StrengthRules.ToHitAdjustment(translated));
        Assert.Equal(damage, StrengthRules.DamageAdjustment(translated));
    }

    [Theory]
    [InlineData(3, -4)]
    [InlineData(5, -2)]
    [InlineData(14, 0)]
    [InlineData(18, 4)]
    [InlineData(25, 6)]
    [InlineData(26, 0)]
    public void DexterityArmorFollowsTheTable(byte dexterity, int expected) =>
        Assert.Equal(expected, DexterityRules.ArmorAdjustment(dexterity));
}
