namespace DeathKnightsOfKrynn.Formats.Graphics;

/// <summary>Which numbered archive Death Knights of Krynn reads a picture, sprite or wall set from.</summary>
public static class DkkArchiveNumbers
{
    /// <summary>portrait.pas:LoadAnimation (91-97): the PIC archive file number for a picture id; others use the current disk.</summary>
    public static int Picture(byte id, int disk) => id switch
    {
        59 or 60 or 78 => 4,
        5 or 24 or 77 or 96 => 5,
        16 or 17 or 19 or 74 or 80 => 6,
        83 => 7,
        _ => disk,
    };

    /// <summary>portrait.pas:LoadAnimation (83-84): the SPRIT archive file number for a sprite id; others use the current disk.</summary>
    public static int Sprite(byte id, int disk) => id is 2 or 64 or 66 or 70 ? 4 : disk;

    /// <summary>
    /// The archive file a wall set block lives in (view3d.pas:LoadWallSet, lines 468-474
    /// and sym8x8.pas:Load8x8Set, lines 41-50): its disk's number.
    /// </summary>
    public static string WallSuffix(byte blockId) => blockId switch
    {
        1 => "1",
        2 => "4",
        3 or 4 => "2",
        5 or 6 => "3",
        7 => "5",
        _ => throw new ArgumentOutOfRangeException(nameof(blockId)),
    };
}
