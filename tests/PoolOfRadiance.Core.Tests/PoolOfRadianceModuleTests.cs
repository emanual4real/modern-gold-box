using ModernGoldBox.Core;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolOfRadianceModuleTests
{
    [Fact]
    public void BuildsOnCoreOnly()
    {
        var module = new PoolOfRadianceModule();

        Assert.Null(module.Base);
        Assert.Equal([PoolOfRadianceModule.LayerId], GameComposer.Compose(module).Layers.Where(layer => layer != "core"));
    }
}
