using DeathKnightsOfKrynn.Formats.Graphics;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The pictures the game keeps loaded: the 8x8 symbol sets, the wall sets'
/// symbol rows, the backdrop and the sky pictures (gameinit.pas, lines
/// 224-229; view3d.pas:LoadWallSet, lines 444-500).
/// </summary>
public sealed class DkkGraphics
{
    public const int SymbolSize = 8;
    public const int BorderSetFirst = 256;
    public const int PictureSize = 88;

    private const int WallRowCount = 16 * WallDefCodec.RowsPerEntry;

    private readonly Func<string, byte[]> readArchive;
    private readonly WallDefCodec wallDefs = new();
    private readonly SymbolSetCodec symbolSets = new();
    private readonly DaxPictureCodec pictures = new(countOf255IsFull: true);
    private readonly byte[]?[] wallRows = new byte[WallRowCount][];
    private readonly List<WallSetLoad> loaded = [];
    private IReadOnlyList<byte[]>? wallSymbols;
    private IReadOnlyList<byte[]>? borderSymbols;

    /// <param name="readArchive">The bytes of a game file, such as WALLDEF1.DAX.</param>
    public DkkGraphics(Func<string, byte[]> readArchive)
    {
        this.readArchive = readArchive ?? throw new ArgumentNullException(nameof(readArchive));
    }

    /// <summary>
    /// The wall sets in memory, oldest load first, for saving: loading them again in
    /// this order gives the same rows, symbols and backdrop.
    /// </summary>
    public IReadOnlyList<WallSetLoad> LoadedWallSets => loaded;

    public DaxPicture? Backdrop { get; private set; }
    public DaxPicture? SkyGround { get; private set; }
    public DaxPicture? EveningSky { get; private set; }

    /// <summary>gameinit.pas, lines 224-229: the border symbols and the sky pictures.</summary>
    public void LoadStartupPictures()
    {
        borderSymbols = symbolSets.Read(readArchive("8X8D1.DAX"), 202);
        var sky = readArchive("SKYGRND.DAX");
        EveningSky = pictures.Read(sky, 1);
        SkyGround = pictures.Read(sky, 2);
    }

    /// <summary>
    /// A symbol's 8x8 pixels, or null for none: symbol 0 and symbols of a set
    /// that is not loaded draw nothing (sym8x8.pas:Put8x8Sym, lines 66-85).
    /// </summary>
    // Unimplemented: symbol sets 1-3, which LoadWallSet fills for slots 1-3.
    // gdconsts.pas:symbolSetFirst and symbolSetLast put every symbol up to 255
    // in set 0, so nothing reads them.
    public byte[]? Symbol(int symbol)
    {
        if (symbol == 0)
        {
            return null;
        }
        if (symbol < BorderSetFirst)
        {
            return wallSymbols is not null && symbol < wallSymbols.Count ? wallSymbols[symbol] : null;
        }
        var index = symbol - BorderSetFirst;
        return borderSymbols is not null && index < borderSymbols.Count ? borderSymbols[index] : null;
    }

    /// <summary>
    /// The symbol a wall type shows in a slice cell (view3d.pas:DrawWallSlice,
    /// line 168). Wall types count from 1 across all loaded entries.
    /// </summary>
    public int WallSymbol(int wallType, int cell)
    {
        var row = wallType - 1;
        return (uint)row < (uint)wallRows.Length && wallRows[row] is { } symbols ? symbols[cell] : 0;
    }

    /// <summary>Applies what a LOAD PIECES command asked for.</summary>
    public void Apply(WallSetsEvent wallSets)
    {
        ArgumentNullException.ThrowIfNull(wallSets);
        foreach (var load in wallSets.Loads)
        {
            // Block 0 has no file (see ScriptMachine.ResolveWallSets); a slot
            // marked unloaded keeps its rows, as in eclvm.pas:665-666.
            if (load.Block is { } block and > 0)
            {
                LoadWallSet(block, load.Slot);
            }
        }
    }

    /// <summary>view3d.pas:LoadWallSet, lines 444-500.</summary>
    public void LoadWallSet(byte block, int slot)
    {
        if (slot > 3)
        {
            return;
        }
        var suffix = WallDefCodec.DiskSuffix(block);
        var entries = wallDefs.Read(readArchive($"WALLDEF{suffix}.DAX"), block);
        if (entries.Count + slot > 4)
        {
            throw new InvalidDataException($"WALLDEF block {block} does not fit slot {slot}.");
        }
        for (var entry = 0; entry < entries.Count; entry++)
        {
            for (var row = 0; row < WallDefCodec.RowsPerEntry; row++)
            {
                wallRows[(slot + entry) * WallDefCodec.RowsPerEntry + row] = entries[entry][row];
            }
        }
        if (slot == 0)
        {
            wallSymbols = symbolSets.Read(readArchive($"8X8D{suffix}.DAX"), block);
        }
        Backdrop = pictures.Read(readArchive($"BACK{suffix}.DAX"), block);
        loaded.RemoveAll(load => load.Slot == slot);
        loaded.Add(new WallSetLoad(slot, block));
    }
}
