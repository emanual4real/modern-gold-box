using DeathKnightsOfKrynn.Core;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Tests;

public sealed class DeathKnightsCombatPolicyTests
{
    [Fact]
    public void TheGameModuleRegistersDkksPolicy()
    {
        var services = GameComposer.Compose(new DeathKnightsGameModule());

        Assert.IsType<DeathKnightsCombatPolicy>(services.Get<ICombatPolicy>());
    }

    [Fact]
    public void SpecialTerrainsFollowDkksCTerr()
    {
        // c_terr.pas (DKK), lines 8-12.
        var special = new DeathKnightsCombatPolicy().SpecialTerrains;

        Assert.Equal(29, special.StinkingCloud);
        Assert.Equal(31, special.Corpse);
        Assert.Equal((byte?)28, special.Cloudkill);
        Assert.Null(special.AcidPool);
    }

    [Fact]
    public void TheTerrainTableIsDkksOwn()
    {
        var policy = new DeathKnightsCombatPolicy();

        // gdconsts.pas (DKK) 1501: 69 entries; entry 37 is open ground (cost 1, blocking 0), unlike CoK's (P-1).
        Assert.Equal(69, policy.TerrainCount);
        Assert.Equal(new CombatTerrain(1, 1, 0, 5), policy.GetTerrain(37));
    }
}
