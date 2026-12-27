namespace ModernGoldBox.Presentation;

/// <summary>
/// The tables of the 3D dungeon view that both games keep the same: the sky colors and the shapes of the ten wall slice forms
/// (Champions of Krynn gdconsts.pas:skyMapArr and viewSliceTable, 313-324; Death Knights of Krynn gdconsts.pas:skyColors, sliceSymbolStart,
/// sliceColumns and sliceRows).
/// </summary>
public static class DungeonViewTables
{
    private static readonly byte[] SkyColors = [0, 15, 4, 11, 13, 2, 9, 14];

    private static readonly int[] SymbolStarts = [0, 2, 6, 10, 22, 38, 54, 110, 132, 154];
    private static readonly int[] Columns = [1, 1, 1, 3, 2, 2, 7, 2, 2, 1];
    private static readonly int[] Rows = [2, 4, 4, 4, 8, 8, 8, 11, 11, 2];

    /// <summary>Where each form's symbols start in a wall definition.</summary>
    public static ReadOnlySpan<int> SliceSymbolStart => SymbolStarts;

    /// <summary>The width of each form, in symbol cells.</summary>
    public static ReadOnlySpan<int> SliceColumns => Columns;

    /// <summary>The height of each form, in symbol cells.</summary>
    public static ReadOnlySpan<int> SliceRows => Rows;

    /// <summary>The EGA color of the sky for a zone's sky selector.</summary>
    // SOURCE DEFECT: CoK mapview.pas:77-81 and DKK mapview.pas:61-65 do not range-check the selector, so past the end of the table (16
    // entries in CoK, the same 8 colors twice; 8 in DKK) they read other data. C# cannot; the port keeps the low three bits, which gives
    // CoK's own color for 8 to 15.
    public static byte SkyColor(int selector) => SkyColors[selector & 7];
}
