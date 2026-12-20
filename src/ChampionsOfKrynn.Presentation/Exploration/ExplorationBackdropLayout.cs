using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>The SKY.DAX blocks gameinit.pas:217-219 loads.</summary>
public enum SkyPictureKind : byte
{
    /// <summary>frontTile: the sky to the north.</summary>
    North = 250,

    /// <summary>edgeTile: the sun.</summary>
    Sun = 251,

    /// <summary>skyTile: the horizon.</summary>
    Horizon = 252,
}

/// <summary>A sky picture's top left cell, counted from the view's.</summary>
public readonly record struct SkyPicturePlacement(
    SkyPictureKind Picture,
    int Column,
    int Row);

public sealed record ExplorationBackdropLayout(
    int Width,
    int Height,
    int SkyHeight,
    int HorizonHeight,
    int FloorHeight)
{
    public static ExplorationBackdropLayout Ega { get; } =
        new(88, 88, 44, 2, 42);

    // gdconsts.pas:313-314 skyMapArr.
    private static readonly byte[] SkyColors =
        [0, 15, 4, 11, 13, 2, 9, 14, 0, 15, 4, 11, 13, 2, 9, 14];

    /// <summary>The EGA color of the sky for a zone sky selector.</summary>
    public static byte SkyColor(ushort selector) =>
        // SOURCE DEFECT: mapview.pas:77-80 does not range-check the word, so
        // above 15 it reads past the 16-entry array. C# cannot; the port
        // keeps the low four bits.
        SkyColors[selector & 0x0F];

    /// <summary>
    /// The pictures view3d.pas:DrawBackdrop draws over the EGA bands
    /// (lines 155-182), in drawing order. The source's view cell 2,2 is
    /// 0,0 here. <paramref name="hour"/> is GBVM_BORDER_WALL, $4BC9, the
    /// clock's hour word.
    /// </summary>
    public static IReadOnlyList<SkyPicturePlacement> SkyPictures(
        byte skyColor,
        byte cellEvent,
        MapFacing facing,
        long hour)
    {
        var pictures = new List<SkyPicturePlacement>(3);
        if (cellEvent < 0x80 && skyColor == 11)
        {
            var borderWall = (int)Math.Clamp(hour, 0, 24);
            (int Column, int Row)? sun = (borderWall, facing) switch
            {
                (>= 1 and <= 5, MapFacing.East) => (7, 5 - borderWall),
                (>= 3 and <= 5, MapFacing.South) => (borderWall - 3, 5 - borderWall),
                (>= 13 and <= 18, MapFacing.West) => (0, borderWall - 13),
                (>= 13 and <= 15, MapFacing.South) => (borderWall - 8, borderWall - 13),
                _ => null,
            };
            if (sun is var (column, row))
            {
                pictures.Add(new(SkyPictureKind.Sun, column, row));
            }
            if (facing == MapFacing.North)
            {
                pictures.Add(new(SkyPictureKind.North, 0, 0));
            }
        }
        pictures.Add(new(SkyPictureKind.Horizon, 0, 5));
        return pictures;
    }
}
