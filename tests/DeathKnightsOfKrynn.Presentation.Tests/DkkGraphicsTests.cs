using DeathKnightsOfKrynn.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// Expectations come from maptiles.pas (DKK): Load24x24Set 38-58, LoadIconAnim 85-109; combatst.pas:LoadCombatTileSet 454-476;
// portrait.pas:LoadBigPic 146-159 (the archives are synthetic).
public sealed class DkkGraphicsTests
{
    private static byte[] Picture(int frames, byte color, int height = 24, int cells = 3) =>
        DkkViewRendererTests.Picture(height, cells, frames, _ => color);

    [Theory]
    [InlineData(true, "DUNGCOM.DAX", 25)]
    [InlineData(false, "WILDCOM.DAX", 38)]
    public void TheCombatTilesAreTheFirstOfTheTerrainArchive(bool dungeon, string name, int tiles)
    {
        var files = new Dictionary<string, byte[]> { [name] = DkkViewRendererTests.Archive((1, Picture(60, 4))) };

        var set = new DkkGraphics(file => files[file]).LoadCombatTiles(dungeon);

        Assert.Equal(tiles, set.Count);
    }

    // maptiles.pas:91-109: the second pose is entry id + 128, and colour 8 is turned to black.
    [Fact]
    public void AMonsterIconHasTwoPosesAndItsColourEightGoesBlack()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["CPIC1.DAX"] = DkkViewRendererTests.Archive((5, Picture(1, 8)), (133, Picture(1, 6))),
        };

        var poses = new DkkGraphics(file => files[file]).LoadMonsterIcon(5);

        Assert.Equal(2, poses.Length);
        Assert.All(poses[0].Pixels, pixel => Assert.Equal(0, pixel));
        Assert.All(poses[1].Pixels, pixel => Assert.Equal(6, pixel));
    }

    // gameinit.pas:225-226: the animation slot cell is COMSPR entry cell - 13, and its second pose adds 128.
    [Fact]
    public void ACombatPoseIsTheEntryOfItsCellAndHalf()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["COMSPR.DAX"] = DkkViewRendererTests.Archive((15, Picture(1, 3)), (143, Picture(1, 5))),
        };
        var graphics = new DkkGraphics(file => files[file]);

        Assert.All(graphics.LoadCombatPose(28, 0)!.Pixels, pixel => Assert.Equal(3, pixel));
        Assert.All(graphics.LoadCombatPose(28, 1)!.Pixels, pixel => Assert.Equal(5, pixel));
        Assert.Null(graphics.LoadCombatPose(20, 0));
    }

    // portrait.pas:146-159: BIGPIC, or BIGPIC1 on disk 5; a missing entry is null.
    [Fact]
    public void TheBigPictureComesFromTheArchiveOfTheDisk()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["BIGPIC2.DAX"] = DkkViewRendererTests.Archive((112, Picture(1, 2))),
            ["BIGPIC1.DAX"] = DkkViewRendererTests.Archive((112, Picture(1, 9))),
        };
        var graphics = new DkkGraphics(file => files[file]) { Disk = 2 };

        Assert.NotNull(graphics.LoadBigPicture(112));
        Assert.Null(graphics.LoadBigPicture(113));

        var disk5 = new DkkGraphics(file => files[file]) { Disk = 5 };
        Assert.All(disk5.LoadBigPicture(112)!.Frames[0], pixel => Assert.Equal(9, pixel));
    }
}
