namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>mapview.pas and view3d.pas (DKK): the CGA view colors a script's selectors give, and the 3D map's coordinate test.</summary>
public static class ViewColorRules
{
    public const byte Black = 0;
    public const byte Blue = 1;
    public const byte Brown = 6;
    public const byte LightGray = 7;
    public const byte DarkGray = 8;
    public const byte White = 15;

    /// <summary>mapview.pas:HorizonUpperColorOf: the ceiling color for a ceiling and floor selector.</summary>
    public static byte HorizonUpperColor(byte selector) => selector switch
    {
        0x08 or 0x41 => Black,
        _ => White,
    };

    /// <summary>mapview.pas:HorizonLowerColorOf: the floor color for a ceiling and floor selector.</summary>
    public static byte HorizonLowerColor(byte selector) => selector == 0x08 ? DarkGray : LightGray;

    /// <summary>mapview.pas:FloorColorOf: the wall color for a wall selector (the name is the source's).</summary>
    public static byte WallColor(byte selector) => selector switch
    {
        0x0B => DarkGray,
        0x06 => Blue,
        _ => Brown,
    };

    /// <summary>view3d.pas:Valid3DCoords: whether a cell is on the 16x16 map.</summary>
    public static bool Valid3DCoords(sbyte col, sbyte row) => col >= 0 && col <= 15 && row >= 0 && row <= 15;
}
