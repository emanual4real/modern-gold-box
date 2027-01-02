using PoolOfRadiance.Core.Combat;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The 8x8 symbol banks and wall sets (OVL34.PAS, Load8x8Bank and Put8x8Symbol; OVL29.PAS:LoadWallSet). Bank 0 holds
/// symbols 1-45, banks 1-3 the wall sets' 46-115, 116-185 and 186-255, and bank 4 the arrows, area map and frames
/// from 256.
/// </summary>
public sealed class PoolOfRadianceGraphics : IDungeonViewArt
{
    // POOLVARS.PAS:1599, SymbolBase.
    private static readonly int[] SymbolBase = [1, 46, 116, 186, 256];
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
    // PORT DEFECT: the editor exchanges colors 0 and 8 on the whole screen (OVL16.PAS:1747); the port exchanges them in the
    // pictures only, so the window behind stays black rather than dark gray.
    public IIconEditorArt IconArt => HeadAndBodyIconArt.FromArchives(readArchive, IconBackingEntry, IconBlacks.Exchanged);

    /// <summary>The cursor and the effect pictures of a fight.</summary>
    public ICombatArt CombatArt => new PoolCombatArt(readArchive);

    /// <summary>
    /// An arena's tiles (OVL10.PAS:631-637, CreateCombatMap): DUNGCOM, or WILDCOM for a fight on the map of the land, and
    /// RANDCOM, as stored. The combat screen's palette, which exchanges colors 0 and 8, is applied to the whole screen
    /// (PoolBattleScreen).
    /// </summary>
    public IReadOnlyList<byte[]> CombatTiles(bool wilderness = false)
    {
        var ground = Picture(wilderness ? "WILDCOM.DAX" : "DUNGCOM.DAX", 1).Frames;
        return [.. CombatTileSet.Compose(ground, ground.Count, Picture("RANDCOM.DAX", 1).Frames)];
    }

    /// <summary>
    /// A monster's two poses: CPIC block and block + 128, color 13 turned to 8 (OVL32.PAS:120-127, LoadPictureSlot), which the
    /// combat screen shows black. None when the archive has no such picture.
    /// </summary>
    public IconImage[] MonsterIcon(int tileSet, byte block)
    {
        try
        {
            return [.. new[] { block, (byte)(block + 128) }.Select(entry =>
            {
                var picture = Picture($"CPIC{tileSet}.DAX", entry);
                var frame = picture.Frames[0].Select(color => color == 13 ? (byte)8 : color).ToArray();
                return HeadAndBodyIconArt.Merge(picture with { Frames = [frame] }, null, null, IconBlacks.AsStored);
            })];
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidDataException or FileNotFoundException)
        {
            return [];
        }
    }

    /// <summary>A character's two poses from its head, body and colors (OVL17.PAS:194-231, BuildCharacterIcon).</summary>
    public IconImage[] FigureIcon(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        // For the combat screen, which exchanges colors 0 and 8 itself.
        var art = HeadAndBodyIconArt.FromArchives(readArchive, IconBackingEntry, IconBlacks.AsStored);
        return art.LoadIcon(character.IconHead, character.IconBody, character.IconSize, character.IconColors) ?? [];
    }

    // The two banks of map tiles, loaded on first use.
    private IReadOnlyList<byte[]>[]? landBanks;

    /// <summary>
    /// A 24x24 tile of the map of the land: the two SQRPACI pictures, with BACPAC over the start of the first
    /// (OVL11.PAS:150-151 and OVL32.PAS:Load24x24Set).
    /// </summary>
    public byte[] LandTile(bool secondBank, int index)
    {
        if (landBanks is null)
        {
            var first = Picture("SQRPACI.DAX", 1).Frames.ToArray();
            var back = Picture("BACPAC.DAX", 1).Frames;
            for (var tile = 0; tile < back.Count && tile < first.Length; tile++)
            {
                first[tile] = back[tile];
            }
            landBanks = [first, Picture("SQRPACI.DAX", 2).Frames];
        }
        return landBanks[secondBank ? 1 : 0][index];
    }

    /// <summary>
    /// The party's marker on the map (OVL32.PAS:LoadPictureSlot and DrawIcon): ICON blocks 0 to 2 and their other halves 128
    /// on, mirrored for south and west, with color 0 transparent (returned as 255) and color 13 black.
    /// </summary>
    public byte[] LandMarker(int frame, bool mirrored)
    {
        var picture = Picture("ICON.DAX", (byte)((frame / 2) + (frame % 2 * 128)));
        var pixels = picture.Frames[0].Select(color => color switch { 0 => (byte)255, 13 => (byte)0, _ => color }).ToArray();
        if (mirrored)
        {
            for (var row = 0; row < picture.Height; row++)
            {
                Array.Reverse(pixels, row * picture.PixelWidth, picture.PixelWidth);
            }
        }
        return pixels;
    }

    public DaxPicture Picture(string archive, byte block) => pictures.Read(readArchive(archive), block);

    /// <summary>Every frame of an animated block, such as the ending's (OVL28.PAS:LoadSpriteList).</summary>
    public DaxPicture Animation(string archive, byte block)
    {
        var codec = new DaxArchiveCodec();
        return codec.TryGetEntry(codec.Read(readArchive(archive)), block) is { } entry
            ? PicAnimationCodec.Read(entry.Data)
            : throw new InvalidDataException($"{archive} has no block {block}.");
    }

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
        var delta = (byte)WallSetRules.SymbolShift(first);
        for (var set = 0; set < sets.Count; set++)
        {
            for (var wall = 0; wall < WallDefCodec.RowsPerEntry; wall++)
            {
                wallRows[(first - 1 + set) * WallDefCodec.RowsPerEntry + wall] = sets[set][wall]
                    .Select(symbol => symbol >= WallSetRules.FirstShiftedSymbol ? (byte)(symbol + delta) : symbol)
                    .ToArray();
            }
            // A block of several sets keeps their symbols in blocks of their own (block 0 counts as 10).
            var symbolBlock = (byte)WallSetRules.SymbolBlock(block == 0 && sets.Count > 1 ? 10 : block, set, sets.Count);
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

/// <summary>
/// The pictures the arena view draws by slot, from COMSPR (OVL11.PAS:152-154, StartGame): pictures 0 to 11 in slots 13 to 24,
/// and picture 25, the cursor (OVL13.PAS:148, AimCursorPicture), which the shared view keeps in its own slot.
/// </summary>
internal sealed class PoolCombatArt(Func<string, byte[]> readArchive) : ICombatArt
{
    private const int FirstSlot = 13;
    private const int LastSlot = 24;
    private const byte CursorEntry = 25;

    public IconImage? LoadCombatPose(byte cell, byte half)
    {
        // OVL32.PAS:120-127, LoadPictureSlot: a slot's second picture is block + 128.
        int? entry = cell == CombatView<PoolCreature>.CursorSlot ? CursorEntry
            : cell is >= FirstSlot and <= LastSlot ? cell - FirstSlot
            : null;
        return entry is int block ? HeadAndBodyIconArt.ArchivePicture(readArchive, "COMSPR.DAX", (byte)(block + half * 128), IconBlacks.AsStored)
            : null;
    }

    // A cloud or a fallen body is the cell's own terrain (PoolCombatView.HasOverlay).
    public IconImage? LoadCombatOverlay(byte code) => null;
}
