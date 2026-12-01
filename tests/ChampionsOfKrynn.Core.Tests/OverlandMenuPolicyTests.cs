using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class OverlandMenuPolicyTests
{
    [Fact]
    public void MovementMenuRequiresWildernessEnabled()
    {
        Assert.True(
            OverlandMenuPolicy.CanEnterMovementMenu(
                wildernessEnabled: true));
        Assert.False(
            OverlandMenuPolicy.CanEnterMovementMenu(
                wildernessEnabled: false));
    }
}
