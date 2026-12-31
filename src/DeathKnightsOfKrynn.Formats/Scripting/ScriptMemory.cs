using System.Text;
using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The addresses a script reads and writes (eclmenu.pas:ReadGbvm, lines
/// 579-619, and WriteGbvm, 514-577): the four zones are plain bytes at their
/// own addresses, and a few addresses are the party's place on the map.
/// </summary>
public sealed class ScriptMemory : IScriptMemory
{
    public const ushort ScriptBase = 0x8000;
    public const int ScriptLength = 0x1E00;

    private readonly byte[] bytes = new byte[0x10000];

    /// <summary>The current character behind zone 1 (eclmenu.pas:416-512).</summary>
    internal CharacterWindow? Character { get; set; }

    public int X { get; set; }
    public int Y { get; set; }
    public MapFacing Facing { get; set; }
    public byte WallAhead { get; set; }
    public byte Event { get; set; }

    /// <summary>Zone 3, which the running script is decoded from.</summary>
    public ReadOnlyMemory<byte> Script => bytes.AsMemory(ScriptBase, ScriptLength);

    public byte this[ushort address]
    {
        get => bytes[address];
        set => bytes[address] = value;
    }

    /// <summary>
    /// The three zones that make up a game's script variables (eclmenu.pas:GbvmZone,
    /// lines 381-388): zone 0 $4B00-$4EFF, zone 2 $7A00-$7BFF and zone 1 $7C00-$7FFF.
    /// </summary>
    public (byte[] Zone0, byte[] Zone1, byte[] Zone2) SaveZones() =>
        (bytes.AsSpan(0x4B00, 0x400).ToArray(),
         bytes.AsSpan(0x7C00, 0x400).ToArray(),
         bytes.AsSpan(0x7A00, 0x200).ToArray());

    public void LoadZones(byte[] zone0, byte[] zone1, byte[] zone2)
    {
        ArgumentNullException.ThrowIfNull(zone0);
        ArgumentNullException.ThrowIfNull(zone1);
        ArgumentNullException.ThrowIfNull(zone2);
        if (zone0.Length != 0x400 || zone1.Length != 0x400 || zone2.Length != 0x200)
        {
            throw new InvalidDataException("A zone has the wrong size.");
        }
        zone0.CopyTo(bytes, 0x4B00);
        zone1.CopyTo(bytes, 0x7C00);
        zone2.CopyTo(bytes, 0x7A00);
    }

    public void LoadScript(ReadOnlySpan<byte> code)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code.Length, ScriptLength, nameof(code));
        bytes.AsSpan(ScriptBase, ScriptLength).Clear();
        code.CopyTo(bytes.AsSpan(ScriptBase));
    }

    /// <summary>Reads a byte, or a word when the operand kind is above 1.</summary>
    public ushort Read(ushort address, EclOperandKind kind)
    {
        if (address == 0x4BEA)
        {
            return (ushort)Facing;
        }
        if (address == 0x4CF8)
        {
            return 1;
        }
        if (address is >= 0x7C00 and <= 0x7FFF && Character?.Read(address) is { } field)
        {
            return field;
        }
        if (InZone(address))
        {
            return (ushort)(bytes[address] | ((byte)kind > 1 ? bytes[address + 1] << 8 : 0));
        }
        return address switch
        {
            0x033D => (ushort)Facing,
            0xC04B => (ushort)(short)X,
            0xC04C => (ushort)(short)Y,
            // A quarter turn in a dungeon, the eight-way facing overland.
            0xC04D => (ushort)(bytes[0x4BE6] == 0 ? (int)Facing : (int)Facing / 2),
            0xC04E => WallAhead,
            0xC04F => Event,
            _ => 0,
        };
    }

    /// <summary>Writes a byte, or a word when the operand kind is above 1.</summary>
    public void Write(ushort address, ushort value, EclOperandKind kind)
    {
        if (InZone(address))
        {
            bytes[address] = (byte)value;
            if ((byte)kind > 1)
            {
                bytes[address + 1] = (byte)(value >> 8);
            }
            if (address is >= 0x7C00 and <= 0x7FFF)
            {
                Character?.Write(address, value);
            }
            return;
        }
        // The wall and ceiling colour selectors ($C059 and $C05F, eclmenu.pas:567-574) are dropped: DOS-specific, mapview.pas
        // uses them only in CGA mode.
        switch (address)
        {
            case 0xC04B:
                X = (sbyte)value;
                break;
            case 0xC04C:
                Y = (sbyte)value;
                break;
            case 0xC04D:
                Facing = (MapFacing)(value % 4 * 2);
                break;
        }
    }

    /// <summary>Renames the current character; false when there is none to rename.</summary>
    internal Func<string, bool>? RenameCurrentCharacter { get; set; }

    public void WriteString(ushort address, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!InZone(address))
        {
            return;
        }
        // eclmenu.pas:635: a string written at $7C00 is the current character's name and stores no bytes.
        if (address == 0x7C00 && RenameCurrentCharacter?.Invoke(text) == true)
        {
            return;
        }
        for (var index = 0; index <= text.Length; index++)
        {
            bytes[(ushort)(address + index)] = index < text.Length ? (byte)text[index] : (byte)0;
        }
    }

    /// <summary>The zero-ended string at an address (eclmenu.pas:DerefGbString, lines 710-737).</summary>
    public string ReadString(ushort address)
    {
        var text = new StringBuilder();
        for (var at = address; InZone(at) && bytes[at] != 0 && text.Length < byte.MaxValue; at++)
        {
            text.Append((char)bytes[at]);
        }
        return text.ToString();
    }

    // eclmenu.pas:GbvmZone, lines 381-388.
    private static bool InZone(ushort address) =>
        address is >= 0x4B00 and <= 0x4EFF or >= 0x7A00 and <= 0x7FFF or >= 0x8000 and <= 0x9DFF;
}
