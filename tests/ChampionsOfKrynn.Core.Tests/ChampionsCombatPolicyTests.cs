using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsCombatPolicyTests
{
    [Fact]
    public void TheGameModuleRegistersCoksPolicy()
    {
        var services = GameComposer.Compose(new ChampionsGameModule());

        Assert.IsType<ChampionsCombatPolicy>(services.Get<ICombatPolicy>());
    }

    [Fact]
    public void SpecialTerrainsFollowCoksCTerr()
    {
        // c_terr.pas (CoK), lines 8-12.
        var special = new ChampionsCombatPolicy().SpecialTerrains;

        Assert.Equal(30, special.StinkingCloud);
        Assert.Equal(31, special.Corpse);
        Assert.Equal((byte?)29, special.AcidPool);
        Assert.Equal((byte?)66, special.Cloudkill); // MG-1: not in CoK's table
    }

    [Fact]
    public void TheTerrainTableIsCoksOwn()
    {
        var policy = new ChampionsCombatPolicy();

        // gdconsts.pas (CoK) 488: 65 entries; entry 37 is impassable and blocks sight, unlike DKK's (P-1).
        Assert.Equal(65, policy.TerrainCount);
        Assert.Equal(new CombatTerrain(255, 1, 2, 5), policy.GetTerrain(37));
    }
}
