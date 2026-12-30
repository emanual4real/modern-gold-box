namespace ModernGoldBox.Core.Items;

/// <summary>
/// What an appraised gem or jewel is worth: in steel in the Krynn games (money.pas:AppraiseMenu, CoK 809-866, DKK 495-551),
/// and twice the numbers in gold pieces in Pool of Radiance (OVL21.PAS:762, AppraiseGems).
/// </summary>
public static class AppraisalValues
{
    /// <summary>
    /// A gem or jewel may be kept by one who can carry one coin's weight more and has fewer than sixteen items.
    /// </summary>
    public static bool MayKeep(long encumbrance, long capacity, int itemCount) =>
        encumbrance + 1 <= capacity && itemCount < 16;

    /// <summary>A kept gem or jewel as an item of its value: the game's item type and the word that names it.</summary>
    public static Item Stone(byte type, byte nameId, ushort value) =>
        new("", type, [0, 0, nameId], 0, 0, false, 0, false, 1, 0, value, 0, 0, 0, null);

    /// <summary>A gem's value from a d100.</summary>
    public static ushort Gem(int roll, int scale = 1) => (ushort)(scale * roll switch
    {
        <= 25 => 5,
        <= 50 => 25,
        <= 70 => 50,
        <= 90 => 250,
        <= 99 => 500,
        _ => 2500,
    });

    /// <summary>A jewel's value from a d100, which picks the range, and a second roll within it.</summary>
    public static ushort Jewel(int roll, IRandom random, int scale = 1)
    {
        ArgumentNullException.ThrowIfNull(random);
        var (spread, bonus) = roll switch
        {
            <= 10 => (450, 50),
            <= 20 => (500, 100),
            <= 40 => (750, 150),
            <= 50 => (1250, 250),
            <= 70 => (2500, 500),
            <= 90 => (3000, 1000),
            _ => (5000, 1000),
        };
        return (ushort)(random.Next(0, (scale * spread) - 1) + (scale * bonus));
    }
}
