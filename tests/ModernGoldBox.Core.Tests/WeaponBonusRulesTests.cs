using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

/// <summary>charhlp.pas:338-374 (DKK) and RES12.PAS:260-308 (Pool of Radiance).</summary>
public sealed class WeaponBonusRulesTests
{
    private static readonly WeaponUser User = new(40, 2, 1, 3);

    [Theory]
    [InlineData(0x00, 41, 2)]
    [InlineData(0x02, 43, 2)]
    [InlineData(0x04, 42, 5)]
    [InlineData(0x01, 43, 4)]
    [InlineData(0x80, 44, 5)]
    public void FlagsPickWhatAdds(byte flags, byte toHit, sbyte damage)
    {
        var result = WeaponBonusRules.Apply(flags, 1, 1, User, arrowPlus: 2, quarrelPlus: 3, racialToHit: 0);

        Assert.Equal((toHit, damage), result);
    }

    [Fact]
    public void RacialBonusAddsToHitOnly()
    {
        var result = WeaponBonusRules.Apply(0, 0, 0, User, 0, 0, racialToHit: 2);

        Assert.Equal(((byte)42, (sbyte)0), result);
    }
}
