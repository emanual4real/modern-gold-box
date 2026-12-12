using System.Text;
using System.Buffers.Binary;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class GbvmMemory
{
    public const ushort Zone0Base = 0x4B00;
    public const ushort Zone0Top = 0x4EFF;
    public const ushort Zone1Base = 0x7C00;
    public const ushort Zone1Top = 0x7FFF;
    public const ushort Zone2Base = 0x7A00;
    public const ushort Zone2Top = 0x7BFF;
    public const ushort Zone3Base = 0x8000;
    public const ushort Zone3Top = 0x9DFF;

    private const int Zone0ByteLength =
        (Zone0Top - Zone0Base + 1) * sizeof(ushort);
    private const int Zone1ByteLength =
        (Zone1Top - Zone1Base + 1) * sizeof(ushort);
    private const int Zone2ByteLength =
        (Zone2Top - Zone2Base + 1) * sizeof(ushort);

    private readonly Memory<byte> zone0;
    private readonly Memory<byte> zone1;
    private readonly Memory<byte> zone2;
    private readonly byte[] zone3 = new byte[Zone3Top - Zone3Base + 1];
    private readonly Dictionary<ushort, ushort> specialRegisters = [];

    public GbvmMemory()
        : this(
            new byte[Zone0ByteLength],
            new byte[Zone1ByteLength],
            new byte[Zone2ByteLength])
    {
    }

    // The banks are little-endian views over storage owned by the
    // caller, so a world state and its scripts share one copy.
    public GbvmMemory(
        Memory<byte> zone0,
        Memory<byte> zone1,
        Memory<byte> zone2)
    {
        if (zone0.Length != Zone0ByteLength ||
            zone1.Length != Zone1ByteLength ||
            zone2.Length != Zone2ByteLength)
        {
            throw new ArgumentException(
                "ECL world zone byte length does not match its word bank.");
        }
        this.zone0 = zone0;
        this.zone1 = zone1;
        this.zone2 = zone2;
    }

    /// <summary>
    /// The current-character fields that zone-1 words read and change
    /// (eclmenu.pas:ReadGbvm, lines 745-749, and WriteGbvm, lines 666-669).
    /// Without one, zone 1 is plain storage.
    /// </summary>
    public IGbvmCharacterWindow? CharacterWindow { get; set; }

    public ushort ReadWord(ushort address)
    {
        if (IsSpecialReadAddress(address))
        {
            return specialRegisters.GetValueOrDefault(address);
        }

        if (CharacterWindow is not null &&
            GetBank(address) == GbvmBank.Zone1 &&
            CharacterWindow.TryRead(
                (ushort)(address - Zone1Base),
                out var characterValue))
        {
            return characterValue;
        }

        return GetBank(address) switch
        {
            GbvmBank.Zone0 => ReadZone(zone0, address - Zone0Base),
            GbvmBank.Zone1 => ReadZone(zone1, address - Zone1Base),
            GbvmBank.Zone2 => ReadZone(zone2, address - Zone2Base),
            GbvmBank.Script => zone3[address - Zone3Base],
            _ => throw AddressError(address),
        };
    }

    public void WriteWord(ushort address, ushort value)
    {
        if (TryWriteSpecial(address, value))
        {
            return;
        }

        switch (GetBank(address))
        {
            case GbvmBank.Zone0:
                WriteZone(zone0, address - Zone0Base, value);
                break;
            case GbvmBank.Zone1:
                WriteZone(zone1, address - Zone1Base, value);
                CharacterWindow?.Write(
                    (ushort)(address - Zone1Base),
                    value);
                break;
            case GbvmBank.Zone2:
                WriteZone(zone2, address - Zone2Base, value);
                break;
            case GbvmBank.Script:
                zone3[address - Zone3Base] = checked((byte)value);
                break;
            default:
                throw AddressError(address);
        }
    }

    public void WriteString(ushort address, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length > byte.MaxValue)
        {
            throw new ArgumentException(
                "GBVM strings cannot exceed 255 characters.",
                nameof(value));
        }

        var bank = GetBank(address);
        var lastAddress = CheckedAddress(address + value.Length);
        if (bank == GbvmBank.Invalid || GetBank(lastAddress) != bank)
        {
            throw new ArgumentOutOfRangeException(
                nameof(address),
                address,
                "The GBVM string crosses a memory-bank boundary.");
        }

        foreach (var character in value)
        {
            if (character > byte.MaxValue)
            {
                throw new ArgumentException(
                    $"GBVM character 0x{(int)character:X4} is not byte-addressable.",
                    nameof(value));
            }
        }

        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            WriteWord(CheckedAddress(address + index), character);
        }

        WriteWord(lastAddress, 0);
    }

    public string ReadString(ushort address, int maximumLength = byte.MaxValue)
    {
        if (maximumLength is < 0 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumLength));
        }

        var bank = GetBank(address);
        if (bank == GbvmBank.Invalid)
        {
            throw AddressError(address);
        }

        var text = new StringBuilder();
        for (var index = 0; index <= maximumLength; index++)
        {
            var current = CheckedAddress(address + index);
            if (GetBank(current) != bank)
            {
                throw new InvalidDataException(
                    "ECL GBVM string crossed a memory-bank boundary before termination.");
            }

            var value = ReadWord(current);
            if (value == 0)
            {
                return text.ToString();
            }

            if (value > byte.MaxValue)
            {
                throw new InvalidDataException(
                    $"ECL GBVM string contains non-byte character 0x{value:X4}.");
            }

            text.Append((char)value);
        }

        throw new InvalidDataException(
            $"ECL GBVM string exceeded {maximumLength} characters without termination.");
    }

    public byte ReadByte(ushort address)
    {
        if (GetBank(address) != GbvmBank.Script)
        {
            throw AddressError(address);
        }

        return zone3[address - Zone3Base];
    }

    public void LoadScript(EclScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (script.Code.Length > zone3.Length)
        {
            throw new InvalidDataException("ECL script code exceeds Zone 3.");
        }

        Array.Clear(zone3);
        script.Code.Span.CopyTo(zone3);
    }

    public void LoadWorldZones(
        ReadOnlySpan<byte> zone0Bytes,
        ReadOnlySpan<byte> zone1Bytes,
        ReadOnlySpan<byte> zone2Bytes)
    {
        LoadZone(zone0, zone0Bytes);
        LoadZone(zone1, zone1Bytes);
        LoadZone(zone2, zone2Bytes);
    }

    public byte[] ReadZone0Bytes() =>
        zone0.ToArray();

    public byte[] ReadZone1Bytes() =>
        zone1.ToArray();

    public byte[] ReadZone2Bytes() =>
        zone2.ToArray();

    private static void LoadZone(
        Memory<byte> destination,
        ReadOnlySpan<byte> source)
    {
        if (source.Length != destination.Length)
        {
            throw new ArgumentException(
                "ECL world zone byte length does not match its word bank.");
        }
        source.CopyTo(destination.Span);
    }

    private static ushort ReadZone(
        Memory<byte> zone,
        int index) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            zone.Span.Slice(
                index * sizeof(ushort),
                sizeof(ushort)));

    private static void WriteZone(
        Memory<byte> zone,
        int index,
        ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone.Span.Slice(
                index * sizeof(ushort),
                sizeof(ushort)),
            value);

    public static GbvmBank GetBank(ushort address)
    {
        if (address is >= Zone0Base and <= Zone0Top)
        {
            return GbvmBank.Zone0;
        }

        if (address is >= Zone1Base and <= Zone1Top)
        {
            return GbvmBank.Zone1;
        }

        if (address is >= Zone2Base and <= Zone2Top)
        {
            return GbvmBank.Zone2;
        }

        if (address is >= Zone3Base and <= Zone3Top)
        {
            return GbvmBank.Script;
        }

        return GbvmBank.Invalid;
    }

    private static ArgumentOutOfRangeException AddressError(ushort address) =>
        new(nameof(address), address, "The address is outside the GBVM memory banks.");

    private static ushort CheckedAddress(int address)
    {
        if (address is < ushort.MinValue or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(address),
                address,
                "The GBVM address overflowed 16 bits.");
        }

        return (ushort)address;
    }

    private static bool IsSpecialReadAddress(ushort address) =>
        address is
            0x00B1 or
            0x00FB or
            0x00FC or
            0x033D or
            0x035F or
            0x03DE or
            0xC04B or
            0xC04C or
            0xC04D or
            0xC04E or
            0xC04F or
            0xC059;

    private bool TryWriteSpecial(ushort address, ushort value)
    {
        if (address is not
            (0x00FB or
             0x00FC or
             0x00B1 or
             0x03DE or
             0x00B8 or
             0x00B9 or
             0xC04B or
             0xC04C or
             0xC04D or
             0xC059 or
             0xC05F or
             0xD022))
        {
            return false;
        }

        specialRegisters[address] = address == 0xC04D
            ? (ushort)(value % 4)
            : value;
        return true;
    }
}
