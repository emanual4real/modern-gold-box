using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The 8x8 symbol banks and wall sets (OVL34.PAS, Load8x8Bank and Put8x8Symbol; OVL29.PAS:LoadWallSet). Bank 0 holds
/// symbols 1-45, banks 1-3 the wall sets' 46-115, 116-185 and 186-255, and bank 4 the arrows, area map and frames
/// from 256.
/// </summary>
public sealed class PoolOfRadianceGraphics : IDungeonViewArt
{
    // POOLVARS.PAS:1599, SymbolBase, and 1600-1603, WallSymbolFloor.
    private static readonly int[] SymbolBase = [1, 46, 116, 186, 256];
    private const byte WallSymbolFloor = 45;
    private const int BankEnd = 287;
    private const int WallSlots = 3;

    private readonly Func<string, byte[]> readArchive;
    private readonly SymbolSetCodec symbols = new();
    private readonly WallDefCodec wallDefs = new();
    private readonly DaxPictureCodec pictures = new();
    private readonly IReadOnlyList<byte[]>?[] banks = new IReadOnlyList<byte[]>?[5];
    private readonly byte[]?[] wallRows = new byte[]?[WallSlots * WallDefCodec.RowsPerEntry];

    public PoolOfRadianceGraphics(Func<string, byte[]> readArchive)
    {
        ArgumentNullException.ThrowIfNull(readArchive);
        this.readArchive = readArchive;
        // OVL11.PAS, StartGame: blocks $CA and $CB of 8X8D1.
        banks[4] = symbols.Read(readArchive("8X8D1.DAX"), 0xCA);
        banks[0] = symbols.Read(readArchive("8X8D1.DAX"), 0xCB);
    }

    // OVL11.PAS:154 and OVL16.PAS:1680: the editor draws COMSPR block $19 behind the icon.
    private const byte IconBackingEntry = 25;

    /// <summary>The combat icon's pictures: CHEAD and CBODY.</summary>
    public IIconEditorArt IconArt => HeadAndBodyIconArt.FromArchives(readArchive, IconBackingEntry);

    public DaxPicture Picture(string archive, byte block) => pictures.Read(readArchive(archive), block);

    /// <summary>The first frame of a PIC block, a script's close-up, or null when the archive has none.</summary>
    public DaxPicture? CloseUp(int tileSet, byte block)
    {
        var archive = readArchive($"PIC{tileSet}.DAX");
        var codec = new DaxArchiveCodec();
        return codec.TryGetEntry(codec.Read(archive), block) is { } entry
            ? PicAnimationCodec.Read(entry.Data, firstFrameOnly: true)
            : null;
    }

    /// <summary>The frames of a SPRIT block, one for each distance, or none when the archive has no such block.</summary>
    public IReadOnlyList<DaxPicture> Sprite(int tileSet, byte block)
    {
        var archive = readArchive($"SPRIT{tileSet}.DAX");
        var codec = new DaxArchiveCodec();
        return codec.TryGetEntry(codec.Read(archive), block) is { } entry ? SpriteAnimationCodec.Read(entry.Data) : [];
    }

    /// <summary>A head five rows high on a body, from a column and row (OVL28.PAS:ShowHeadBodySprites).</summary>
    public void DrawHeadAndBody(IndexedCanvas canvas, int tileSet, byte head, byte body, int column, int row)
    {
        Put($"HEAD{tileSet}.DAX", head, row);
        Put($"BODY{tileSet}.DAX", body, row + 5);

        void Put(string archive, byte block, int top)
        {
            var picture = Picture(archive, block);
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, column * 8, top * 8);
        }
    }

    /// <summary>Loads a WALLDEF block into the wall slots from <paramref name="first"/> (1-3), with its symbols.</summary>
    /// <returns>The slots filled.</returns>
    public int LoadWallSet(int tileSet, byte block, int first)
    {
        var sets = wallDefs.Read(readArchive($"WALLDEF{tileSet}.DAX"), block);
        if (first < 1 || first + sets.Count > WallSlots + 1)
        {
            throw new InvalidDataException($"WALLDEF{tileSet} block {block} does not fit slot {first}.");
        }
        // Every set of the block moves by the first slot's offset.
        var delta = (byte)(SymbolBase[first] - SymbolBase[1]);
        for (var set = 0; set < sets.Count; set++)
        {
            for (var wall = 0; wall < WallDefCodec.RowsPerEntry; wall++)
            {
                wallRows[(first - 1 + set) * WallDefCodec.RowsPerEntry + wall] = sets[set][wall]
                    .Select(symbol => symbol >= WallSymbolFloor ? (byte)(symbol + delta) : symbol)
                    .ToArray();
            }
            // A block of several sets keeps their symbols in blocks of their own (block 0 counts as 10).
            var symbolBlock = sets.Count > 1 ? (byte)((block == 0 ? 10 : block) * 10 + set + 1) : block;
            banks[first + set] = symbols.Read(readArchive($"8X8D{tileSet}.DAX"), symbolBlock);
        }
        return sets.Count;
    }

    public byte[]? Symbol(int number)
    {
        if (number is < 1 or >= BankEnd)
        {
            return null;
        }
        var bank = Array.FindLastIndex(SymbolBase, start => number >= start);
        var index = number - SymbolBase[bank];
        return banks[bank] is { } set && index < set.Count ? set[index] : null;
    }

    public int WallSymbol(int wallType, int cell) =>
        wallType >= 1 && wallType <= wallRows.Length && wallRows[wallType - 1] is { } row ? row[cell] : 0;
}
