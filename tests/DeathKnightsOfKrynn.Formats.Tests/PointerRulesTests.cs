using DeathKnightsOfKrynn.Core.Input;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from mouse.pas (DKK) MouseDirection 115 and joystick.pas JoyZone 61, GetJoystick 113.
public sealed class PointerRulesTests
{
    [Theory]
    [InlineData(10, 10, 10, 2, 72)]  // up
    [InlineData(10, 10, 20, 10, 77)] // right
    [InlineData(10, 10, 10, 20, 80)] // down
    [InlineData(10, 10, 2, 10, 75)]  // left
    [InlineData(10, 10, 18, 2, 73)]  // up-right
    [InlineData(10, 10, 18, 18, 81)] // down-right
    [InlineData(10, 10, 2, 18, 79)]  // down-left
    [InlineData(10, 10, 2, 2, 71)]   // up-left
    [InlineData(10, 10, 10, 10, 72)] // no move counts as north
    public void MouseMoveGivesTheKeyOfItsSector(int ox, int oy, int nx, int ny, int key) =>
        Assert.Equal(key, PointerRules.MouseDirection(ox, oy, nx, ny));

    private static readonly ushort[] Thresholds = [10, 20, 30, 40, 50];

    [Theory]
    [InlineData(35, 35, 8)]  // centre
    [InlineData(35, 5, 0)]   // top middle
    [InlineData(60, 5, 1)]   // top right
    [InlineData(60, 35, 2)]  // right
    [InlineData(60, 60, 3)]  // bottom right
    [InlineData(35, 60, 4)]  // bottom
    [InlineData(5, 60, 5)]   // bottom left
    [InlineData(5, 35, 6)]   // left
    [InlineData(5, 5, 7)]    // top left
    public void StickZonesFollowTheThresholds(int x, int y, int zone) =>
        Assert.Equal(zone, PointerRules.JoyZone((ushort)x, (ushort)y, Thresholds, Thresholds));

    [Fact]
    public void ButtonTwoWinsOverButtonOne()
    {
        Assert.Equal(2, PointerRules.JoystickButton(true, true));
        Assert.Equal(1, PointerRules.JoystickButton(true, false));
        Assert.Equal(0, PointerRules.JoystickButton(false, false));
    }
}
