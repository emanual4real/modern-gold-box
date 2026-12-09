namespace ChampionsOfKrynn.Presentation.Frames;

public static class OriginalFrameLayout
{
    public const int WindowFrameTileCount = 18;

    private static readonly byte[] TopTiles =
    [
        0, 0, 0, 0, 0, 0, 0, 1, 0, 2,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 0,
        2, 0, 0, 0, 0, 0, 0, 0, 0, 1,
        0, 2, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    public static int WindowTopTile(
        int column,
        int junction0 = 0,
        int junction1 = 0,
        int junction2 = 0) =>
        column switch
        {
            < 0 or > 39 => throw new ArgumentOutOfRangeException(
                nameof(column)),
            8 => junction0 + 10,
            19 => junction1 + 6,
            30 => junction2 + 14,
            _ => TopTiles[column],
        };

    public static int WindowSideTile(
        int row,
        bool plainMiddle = true) =>
        row switch
        {
            < 0 or > 23 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            >= 15 and <= 17 when plainMiddle => 4,
            0 or 23 => 0,
            1 or 17 => 3,
            15 or 22 => 5,
            16 => 0,
            _ => 4,
        };

    public static bool IsCreditsRule(int row) =>
        row is 0 or 4 or 20 or 23;

    public static int CreditsSideTile(int row) =>
        row switch
        {
            < 0 or > 23 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            1 or 5 or 21 => 3,
            3 or 19 or 22 => 5,
            _ => 4,
        };

    public static int ViewDividerTile(int row) =>
        row switch
        {
            < 0 or > 16 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            0 or 16 => 0,
            1 or 15 => row == 1 ? 3 : 5,
            _ => 4,
        };

    public static int InsetLeftTile(int row) =>
        row switch
        {
            < 2 or > 14 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            2 or 14 => 0,
            3 or 13 => row == 3 ? 3 : 5,
            _ => 4,
        };

    public static int InsetRightTile(int row) =>
        InsetLeftTile(row);

    public static int CombatSideTile(int row) =>
        row switch
        {
            < 0 or > 22 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            0 or 22 => 0,
            1 => 3,
            21 => 5,
            _ => 4,
        };

    public static int SheetSideTile(int row) =>
        row switch
        {
            < 0 or > 22 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            0 or 8 or 16 or 20 => 0,
            1 or 9 or 17 or 21 => 3,
            7 or 15 or 19 or 22 => 5,
            _ => 4,
        };

    public static int SheetDividerTile(int row) =>
        row switch
        {
            < 9 or > 19 => throw new ArgumentOutOfRangeException(
                nameof(row)),
            9 or 17 => 3,
            15 or 19 => 5,
            16 => 0,
            _ => 4,
        };
}
