using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatMovingIconFacingTests
{
    // charhlp.pas:1040-1046 BuildIconFacings: half 0 straight, half 0
    // mirrored, half 1 mirrored, half 1 straight.
    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, true)]
    [InlineData(2, 1, true)]
    [InlineData(3, 1, false)]
    public void FourFrameSheetFollowsBuildIconFacings(byte frame, byte half, bool mirror)
    {
        Assert.Equal((half, mirror), CombatMovingIconFacing.Resolve(4, frame, mirror: false));
        Assert.Equal((half, mirror), CombatMovingIconFacing.Resolve(4, frame, mirror: true));
    }

    // cbtacts.pas:1367-1374 and 1393-1406: a one- or two-frame sheet keeps
    // AnimateMissile's mirroring, frame n of a two-frame sheet drawing half n.
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 0, 0)]
    [InlineData(2, 1, 1)]
    public void OtherSheetsKeepTheirMirroring(byte frameCount, byte frame, byte half)
    {
        Assert.Equal((half, true), CombatMovingIconFacing.Resolve(frameCount, frame, mirror: true));
        Assert.Equal((half, false), CombatMovingIconFacing.Resolve(frameCount, frame, mirror: false));
    }
}
