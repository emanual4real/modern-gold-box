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

    /// <summary>GDVars.diskNumber: the PIC archive for a picture the source does not pin to a disk.</summary>
    public int Disk { get; set; } = 1;

    /// <summary>
    /// portrait.pas:LoadBigPic (146-159): BIGPIC (disk 5 uses BIGPIC1) entry <paramref name="id"/>, 112 and up; the picture of the overland
    /// map is 112. Null when the archive has no such entry. Loading the same id again keeps the picture (GDVars.bigId).
    /// </summary>
    // PORT DEFECT: blit.pas:LoadPic (213-246) leaves the picture empty when the entry is missing; this returns null and nothing is drawn.
    public DaxPicture? LoadBigPicture(byte id)
    {
        if (bigPictureId == id)
        {
            return bigPicture;
        }
        var archive = readArchive($"BIGPIC{(Disk == 5 ? 1 : Disk)}.DAX");
        var codec = new DaxArchiveCodec();
        bigPicture = codec.TryGetEntry(codec.Read(archive), id) is null ? null : pictures.Read(archive, id);
        bigPictureId = id;
        return bigPicture;
    }

    /// <summary>intro.pas:Introduction (68-82): TITLE.DAX entry <paramref name="id"/>, 1 to 4, loaded as the picture mode says (no mask). Null when missing.</summary>
    // PORT DEFECT: blit.pas:LoadPic (213-246) leaves the picture empty when the entry is missing; this returns null and nothing is drawn.
    public DaxPicture? LoadTitlePicture(byte id)
    {
        var archive = readArchive("TITLE.DAX");
        var codec = new DaxArchiveCodec();
        return codec.TryGetEntry(codec.Read(archive), id) is null ? null : pictures.Read(archive, id);
    }

    /// <summary>gameinit.pas:227: the party marker of the overland map, 8X8D1 entry 204 (one cell), loaded once.</summary>
    public DaxPicture? Cursor => cursor ??= pictures.Read(readArchive("8X8D1.DAX"), 204);

    private DaxPicture? cursor;
    /// <summary>
    /// combatst.pas:LoadCombatTileSet (454-476): the 24 by 24 pixel tiles of the arena's ground, DUNGCOM entry 1 (25 tiles) in a dungeon and WILDCOM
    /// entry 1 (38 tiles) on the overland map (maptiles.pas:Load24x24Set, 38-58). A terrain's tile is its <c>Code</c>.
    /// </summary>
    public IReadOnlyList<byte[]> LoadCombatTiles(bool dungeon)
    {
        var picture = pictures.Read(readArchive(dungeon ? "DUNGCOM.DAX" : "WILDCOM.DAX"), 1);
        return picture.Frames.Take(dungeon ? 25 : 38).ToArray();
    }

    /// <summary>
    /// maptiles.pas:LoadIconAnim('CPIC', id) (91-109): a monster's combat icon, CPIC1 entry id and id + 128 for its second pose, its colour 8
    /// turned to black (gdconsts.pas:iconRemapTo). Black is transparent.
    /// </summary>
    // PORT DEFECT: the source draws a CGA icon without the colour 8 remap (maptiles.pas:100-107); there is no CGA mode here.
    public IconImage[] LoadMonsterIcon(byte id)
    {
        var archive = readArchive("CPIC1.DAX");
        var poses = new IconImage[2];
        for (var pose = 0; pose < 2; pose++)
        {
            var picture = pictures.Read(archive, (byte)(id + pose * 128));
            poses[pose] = new IconImage(picture.PixelWidth, picture.Height, Recolor(picture.Frames[0], null));
        }
        return poses;
    }

    /// <summary>
    /// maptiles.pas:LoadIconAnim('COMSPR', id) (85-94) as gameinit.pas:225-226 loads it: the overlay a cloud or a fallen body is drawn with
    /// over the terrain beneath, COMSPR entry <paramref name="id"/> (a terrain's tile code), its first pose, colour 8 turned to black. Null when
    /// the archive has no such entry.
    /// </summary>
    public IconImage? LoadCombatOverlay(byte id)
    {
        var archive = readArchive("COMSPR.DAX");
        if (new DaxArchiveCodec().TryGetEntry(new DaxArchiveCodec().Read(archive), id) is null)
        {
            return null;
        }
        var picture = pictures.Read(archive, id);
        return new IconImage(picture.PixelWidth, picture.Height, Recolor(picture.Frames[0], null));
    }

    /// <summary>
    /// maptiles.pas:LoadIconAnim('COMSPR', entry) (85-94) as gameinit.pas:225-226 loads the animation slot <paramref name="cell"/> (13 to 34, COMSPR
    /// entry <c>cell - 13</c>): its pose <paramref name="half"/>, 0 or 1 (entry plus 128). Null when the archive has no such entry.
    /// </summary>
    public IconImage? LoadCombatPose(byte cell, byte half)
    {
        var archive = readArchive("COMSPR.DAX");
        var entry = (byte)(cell - 13 + half * 128);
        if (new DaxArchiveCodec().TryGetEntry(new DaxArchiveCodec().Read(archive), entry) is null)
        {
            return null;
        }
        var picture = pictures.Read(archive, entry);
        return new IconImage(picture.PixelWidth, picture.Height, Recolor(picture.Frames[0], null));
    }

    private DaxPicture? bigPicture;
    private int bigPictureId = -1;

    public DaxPicture? Backdrop { get; private set; }
    public DaxPicture? SkyGround { get; private set; }
    public DaxPicture? EveningSky { get; private set; }

    /// <summary>
    /// portrait.pas:LoadAnimation('PIC', id): the picture, or null when the archive has no such entry. Only the first frame is drawn
    /// (<see cref="Disk"/> picks the archive; see <see cref="PicAnimationCodec.ArchiveNumber"/>).
    /// </summary>
    // PORT DEFECT: portrait.pas:LoadAnimation (91-97) reports 'PIC not found' for a missing entry; this returns null and the screen
    // is drawn without the picture. Animation frames after the first are not played (the shop, temple and vault show frame 1).
    public DaxPicture? LoadPicture(byte id)
    {
        var archive = readArchive($"PIC{PicAnimationCodec.ArchiveNumber(id, Disk)}.DAX");
        var entry = new DaxArchiveCodec().TryGetEntry(new DaxArchiveCodec().Read(archive), id);
        return entry is null ? null : PicAnimationCodec.Read(new DaxArchiveCodec().ReadEntry(archive, id, 65535).Data);
    }

    /// <summary>
    /// portrait.pas:LoadAnimation('SPRIT', id): the monster's sprite for the 3D view, one frame for each distance 1 to 3, or null when the archive
    /// has no such entry (the source prints 'PIC not found' and draws none).
    /// </summary>
    public IReadOnlyList<DaxPicture>? LoadSprite(byte id)
    {
        var archive = readArchive($"SPRIT{SpriteAnimationCodec.ArchiveNumber(id, Disk)}.DAX");
        var dax = new DaxArchiveCodec();
        return dax.TryGetEntry(dax.Read(archive), id) is null ? null : SpriteAnimationCodec.Read(dax.ReadEntry(archive, id, 65535).Data);
    }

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

    /// <summary>The palette entry each of the six icon colors repaints (gdconsts.pas:iconColorSlots, 2061); +8 is its bright pair.</summary>
    private static readonly byte[] IconColorSlots = [1, 2, 3, 4, 6, 7];

    /// <summary>
    /// saveload.pas:LoadCharIconAnim (241-281) and maptiles.pas:LoadIconAnim (74-79): the head and body pictures of a character's combat icon
    /// (CHEAD and CBODY, entry head or body, +64 for the large size; the second frame is entry +128), merged with an OR as
    /// saveload.pas:MergeIcon does, color 8 turned to black (gdconsts.pas:iconRemapTo), and, with <paramref name="colors"/>, each of the six
    /// icon colors repainted (low nibble for its color, high nibble for the color + 8). A transparent pixel is <see cref="IconImage.Transparent"/>.
    /// </summary>
    // PORT DEFECT: the source draws a CGA icon without the color 8 remap (saveload.pas:254-258); there is no CGA mode here.
    public IconImage[] LoadCharIcon(byte head, byte body, byte size, IReadOnlyList<byte>? colors)
    {
        var offset = size == 2 ? 64 : 0;
        var headArchive = readArchive("CHEAD.DAX");
        var bodyArchive = readArchive("CBODY.DAX");
        var frames = new IconImage[2];
        for (var frame = 0; frame < 2; frame++)
        {
            var headPicture = pictures.Read(headArchive, (byte)(head + offset + frame * 128));
            var bodyPicture = pictures.Read(bodyArchive, (byte)(body + offset + frame * 128));
            var width = bodyPicture.PixelWidth;
            var height = bodyPicture.Height;
            var pixels = bodyPicture.Frames[0].ToArray();
            var overlay = headPicture.Frames[0];
            for (var index = 0; index < pixels.Length && index < overlay.Length; index++)
            {
                pixels[index] |= overlay[index];
            }
            frames[frame] = new IconImage(width, height, Recolor(pixels, colors));
        }
        return frames;
    }

    private static byte[] Recolor(byte[] pixels, IReadOnlyList<byte>? colors)
    {
        var table = new byte[16];
        for (var index = 0; index < 16; index++)
        {
            table[index] = (byte)(index == 8 ? 0 : index);
        }
        if (colors is not null)
        {
            // saveload.pas:263-272 runs after the 8 to 0 remap, on the colors it left.
            for (var slot = 0; slot < 6 && slot < colors.Count; slot++)
            {
                table[IconColorSlots[slot]] = (byte)(colors[slot] & 0x0F);
                table[IconColorSlots[slot] + 8] = (byte)((colors[slot] & 0xF0) >> 4);
            }
        }
        var result = new byte[pixels.Length];
        for (var index = 0; index < pixels.Length; index++)
        {
            result[index] = pixels[index] == 0 ? IconImage.Transparent : table[pixels[index] & 0x0F];
        }
        return result;
    }
}

/// <summary>A combat icon pose: width and height in pixels, and the colors with <see cref="Transparent"/> where nothing is drawn.</summary>
public sealed record IconImage(int Width, int Height, byte[] Pixels)
{
    public const byte Transparent = 255;
}
