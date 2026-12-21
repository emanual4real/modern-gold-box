namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// GDVars.currentDisk: which NAME&lt;n&gt;.DAX archives the game reads. A new
/// game starts on disk 1 (gameinit.pas:160), a script write to $7F12 picks
/// another (daxio.pas:PushState, lines 367-371) and a save keeps it.
/// </summary>
public sealed class GameDisk
{
    /// <summary>zone1 offset $312 (eclmenu.pas, lines 565 and 625).</summary>
    public const ushort Address = 0x7F12;

    private const byte LastDisk = 3;

    public byte Number { get; private set; } = 1;

    /// <summary>A script names a disk side; two sides make a disk.</summary>
    public void Select(ushort side) => Number = (byte)(((byte)side + 1) >> 1);

    /// <summary>
    /// Takes the disk a save recorded. Saves made before disk switching
    /// hold 0, which is disk 1.
    /// </summary>
    public void Restore(byte disk) =>
        Number = disk is >= 1 and <= LastDisk ? disk : (byte)1;
}
