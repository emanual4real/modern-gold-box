using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>
/// The addresses a Pool of Radiance script reads and writes (OVL07.PAS:MemRegion, ReadVmWord and WriteVmWord): three blocks of
/// words, the bytes of the loaded script, and the party's place on the map. A word block holds one word at each address.
/// </summary>
// Unimplemented: the selected character behind $6B00 to $6EFF (its name at $6B00 and the fields of OVL07.PAS:GetCharacterVar
// and SetCharacterVar, 373-515), and the tile set and wall sets a write there changes. Those addresses are plain words.
public sealed class PoolScriptMemory : IScriptMemory
{
    private const ushort GameVariables = 0x4900;
    private const ushort SecondVariables = 0x6B00;
    private const ushort ThirdVariables = 0x9700;
    private const int CodeLength = 0x1E00;

    private readonly ushort[] game = new ushort[0x400];
    private readonly ushort[] second = new ushort[0x400];
    private readonly ushort[] third = new ushort[0x200];
    private readonly byte[] code = new byte[CodeLength];

    public int Column { get; set; }
    public int Row { get; set; }
    public MapFacing Facing { get; set; }
    public byte WallAhead { get; set; }
    public byte Event { get; set; }

    /// <summary>A script moved or turned the party (OVL07.PAS:550-578); the host clears it when it has drawn the view.</summary>
    public bool PartyMoved { get; set; }

    /// <summary>The loaded script, which it can write to.</summary>
    public ReadOnlyMemory<byte> Code => code;

    public ushort this[ushort address]
    {
        get => Read(address, EclOperandKind.WordAddress);
        set => Write(address, value, EclOperandKind.WordAddress);
    }

    /// <summary>Replaces the script (OVL07.PAS:LoadEcl, 182-200).</summary>
    public void LoadCode(ReadOnlySpan<byte> script)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(script.Length, CodeLength, nameof(script));
        Array.Clear(code);
        script.CopyTo(code);
    }

    // SOURCE DEFECT: OVL07.PAS:597-638 (ReadVmWord) leaves the result unassigned for an address it does not know; C# has to
    // give a value, and gives 0.
    // Unimplemented: the engine's words at $B1, $FB and $FC, which read 0.
    public ushort Read(ushort address, EclOperandKind kind) => address switch
    {
        _ when Words(address, out var block, out var index) => block[index],
        >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength => code[address - PoolOfRadianceEcl.CodeBase],
        0x033D => (ushort)Facing,
        0xC04B => (ushort)(short)Column,
        0xC04C => (ushort)(short)Row,
        0xC04D => (ushort)((int)Facing / 2),
        0xC04E => WallAhead,
        0xC04F => Event,
        _ => 0,
    };

    // Unimplemented: the sound code at $3DE, the words at $B8 and $B9 and the view codes at $C059 and $C05F
    // (OVL07.PAS:538-590); the writes are dropped.
    public void Write(ushort address, ushort value, EclOperandKind kind)
    {
        if (Words(address, out var block, out var index))
        {
            block[index] = value;
            return;
        }
        switch (address)
        {
            case >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength:
                code[address - PoolOfRadianceEcl.CodeBase] = (byte)value;
                break;
            case 0xC04B:
                Column = (sbyte)value;
                PartyMoved = true;
                break;
            case 0xC04C:
                Row = (sbyte)value;
                PartyMoved = true;
                break;
            case 0xC04D:
                // A quarter turn, taken modulo 4.
                Facing = (MapFacing)(value % 4 * 2);
                PartyMoved = true;
                break;
        }
    }

    /// <summary>The string at an address, a character in each word or byte up to a 0 (OVL07.PAS:ReadVmString, 741-780).</summary>
    public string ReadString(ushort address)
    {
        var text = new System.Text.StringBuilder();
        for (var at = address; IsStored(at) && text.Length < byte.MaxValue; at++)
        {
            var letter = (byte)Read(at, EclOperandKind.WordAddress);
            if (letter == 0)
            {
                break;
            }
            text.Append((char)letter);
        }
        return text.ToString();
    }

    /// <summary>Stores a string and its ending 0 (OVL07.PAS:WriteVmString, 641-679).</summary>
    // SOURCE DEFECT: OVL07.PAS:641-679 writes past the end of a block for a string that does not fit; the port stops there.
    public void WriteString(ushort address, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var index = 0; index <= text.Length; index++)
        {
            var at = (ushort)(address + index);
            if (!IsStored(at))
            {
                return;
            }
            Write(at, index < text.Length ? (byte)text[index] : (ushort)0, EclOperandKind.WordAddress);
        }
    }

    private bool IsStored(ushort address) =>
        Words(address, out _, out _) || address is >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength;

    private bool Words(ushort address, out ushort[] block, out int index)
    {
        (block, index) = address switch
        {
            >= GameVariables and < GameVariables + 0x400 => (game, address - GameVariables),
            >= SecondVariables and < SecondVariables + 0x400 => (second, address - SecondVariables),
            >= ThirdVariables and < ThirdVariables + 0x200 => (third, address - ThirdVariables),
            _ => (Array.Empty<ushort>(), -1),
        };
        return index >= 0;
    }
}
