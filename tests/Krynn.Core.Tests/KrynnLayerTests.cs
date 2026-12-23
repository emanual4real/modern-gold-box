using ChampionsOfKrynn.Core;
using DeathKnightsOfKrynn.Core;
using ModernGoldBox.Core;

namespace Krynn.Core.Tests;

public sealed class KrynnLayerTests
{
    [Fact]
    public void BothGamesBuildOnTheKrynnLayerOverCore()
    {
        Assert.Equal(["core", "krynn", "cok"], GameComposer.Compose(new ChampionsGameModule()).Layers);
        Assert.Equal(["core", "krynn", "dkk"], GameComposer.Compose(new DeathKnightsGameModule()).Layers);
    }
}
