namespace ModernGoldBox.Formats;

/// <summary>
/// What loading a WALLDEF block into the wall slots 1 to 3 does besides reading it (CoK view3d.pas:LoadWallSet
/// 496-560, PoR OVL29.PAS:LoadWallSet 486-545, which follow the same rules).
/// </summary>
public static class WallSetRules
{
    /// <summary>A wall symbol from this number up is in the slot's own bank and moves with the slot.</summary>
    public const int FirstShiftedSymbol = 45;

    private const int SymbolsPerSlot = 70;
    private const int LastSlot = 3;

    /// <summary>How far a set loaded from <paramref name="firstSlot"/> moves its symbols: every set of a block by the first's.</summary>
    public static int SymbolShift(int firstSlot) => (firstSlot - 1) * SymbolsPerSlot;

    /// <summary>
    /// The 8X8D block with the symbols of a set, counted from 0: a block of several sets keeps each set's symbols in a
    /// block of its own.
    /// </summary>
    public static int SymbolBlock(int block, int set, int sets) => sets > 1 ? (block * 10) + set + 1 : block;

    /// <summary>
    /// What a saved game keeps of a load, for each slot it fills: the block and the slot at the first, and -1 and -1 at the
    /// others, which the first's load brings back.
    /// </summary>
    public static IEnumerable<(int Slot, short Block, short First)> SlotRecords(int firstSlot, int sets, short block)
    {
        for (var slot = firstSlot; slot < firstSlot + sets && slot <= LastSlot; slot++)
        {
            yield return slot == firstSlot ? (slot, block, (short)firstSlot) : (slot, (short)-1, (short)-1);
        }
    }
}
