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

    /// <summary>The disk behind $7F12; null leaves it an ordinary word.</summary>
    public GameDisk? Disk { get; set; }

    /// <summary>
    /// zone0^.vars[VIEW_3D] (c_gbvm.pas): nonzero in the 3D view, 0 on the
    /// overland map.
    /// </summary>
    public const ushort View3DAddress = 0x4BE6;

    /// <summary>
    /// GDVars.interfaceState, which a script write that changes VIEW_3D
    /// switches (eclmenu.pas:WriteGbvm, lines 655-662). Without one, the
    /// word is plain storage.
    /// </summary>
    public IGbvmInterfaceWindow? InterfaceWindow { get; set; }

    /// <summary>
    /// The party map position behind $C04B..$C04F, $4BEA and $033D
    /// (eclmenu.pas:ReadGbvm, lines 754-778, and WriteGbvm, lines
    /// 675-725). Without an attached map the GBVM keeps its own copy.
    /// </summary>
    public IGbvmMapWindow MapWindow { get; set; } = new GbvmMapRegisters();

    /// <summary>
    /// GDVars.sndEffect, set by a write to $03DE (eclmenu.pas:680) and
    /// played by CALL $3204 (eclvm.pas:EclCall).
    /// </summary>
    public ushort SoundEffect { get; private set; }

    /// <summary>
    /// GDVars.floorColorSel, set by a write to $C059 (eclmenu.pas:714-717).
    /// </summary>
    // The floor and horizon selections colour only the CGA view (mapview.pas:81-90); EGA draws the floor dark gray,
    // so the view does not use them. viewColorsChanged's redraw request (eclvm.pas:1726-1734) is not tracked.
    public byte FloorColorSelection { get; private set; }

    /// <summary>
    /// GDVars.partyMoved: a script wrote the party's x, y or facing since
    /// the map view was last redrawn (eclmenu.pas:688, 694, 711). CALL
    /// $AE11 consumes it (eclvm.pas:1726-1738).
    /// </summary>
    public bool PartyMoved { get; set; }

    /// <summary>
    /// GDVars.horizonColorSel, set by a write to $C05F
    /// (eclmenu.pas:719-722).
    /// </summary>
    public byte HorizonColorSelection { get; private set; }

    public ushort ReadWord(ushort address)
    {
        var bank = GetBank(address);
        if (bank == GbvmBank.Invalid)
        {
            return ReadOutsideZones(address);
        }

        // eclmenu.pas:ReadGbvm, lines 741-742: zone-0 word $4BEA reads
        // the party facing instead of the zone.
        if (address == 0x4BEA)
        {
            return MapWindow.Facing;
        }

        // eclmenu.pas:SpecialReadZ1, line 565.
        if (Disk is not null && address == GameDisk.Address)
        {
            return Disk.Number;
        }

        if (CharacterWindow is not null &&
            bank == GbvmBank.Zone1 &&
            CharacterWindow.TryRead(
                (ushort)(address - Zone1Base),
                out var characterValue))
        {
            return characterValue;
        }

        return bank switch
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
        switch (GetBank(address))
        {
            case GbvmBank.Zone0:
                // eclmenu.pas:WriteGbvm, lines 652-654: a write to $4BFD or
                // $4BFE requests a sky redraw. The port redraws every frame
                // and reads the words live (ExplorationSession.SkyColor).
                // eclmenu.pas:WriteGbvm, lines 655-662: a write that
                // changes $4BE6 (VIEW_3D) switches the interface between
                // the overland map (0) and the 3D view (any other value).
                var viewChanged = address == View3DAddress &&
                    ReadZone(zone0, address - Zone0Base) != value;
                WriteZone(zone0, address - Zone0Base, value);
                if (viewChanged)
                {
                    InterfaceWindow?.View3DChanged(value != 0);
                }
                break;
            case GbvmBank.Zone1:
                WriteZone(zone1, address - Zone1Base, value);
                // eclmenu.pas:SpecialWriteZ1, line 625.
                if (address == GameDisk.Address)
                {
                    Disk?.Select(value);
                }
                CharacterWindow?.Write(
                    (ushort)(address - Zone1Base),
                    value);
                break;
            case GbvmBank.Zone2:
                WriteZone(zone2, address - Zone2Base, value);
                break;
            case GbvmBank.Script:
                // eclmenu.pas:WriteGbvm, line 673: zone 3 is a byte array
                // (types.pas:568) and range checks are off (TPC.CFG /$R-),
                // so the word's low byte is stored.
                zone3[address - Zone3Base] = unchecked((byte)value);
                break;
            default:
                WriteOutsideZones(address, value);
                break;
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

        // eclmenu.pas:WriteGbvmString, lines 797-798: a string written to the zone-1 base address renames the current
        // character and stores no words.
        if (address == Zone1Base && CharacterWindow?.TryRename(value) == true)
        {
            return;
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

        if (address == Zone1Base &&
            CharacterWindow?.ReadName() is { } name)
        {
            return name;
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

    // eclmenu.pas:ReadGbvm, lines 754-777: the pseudo-registers outside
    // the four zones.
    private ushort ReadOutsideZones(ushort address)
    {
        if (address < 0xC04B)
        {
            return address switch
            {
                // readRegister1..3 (gdvars.pas:643-647) are never written,
                // so they keep their zero start value (lines 757-759).
                0x00B1 or 0x00FB or 0x00FC => 0,
                0x033D => MapWindow.Facing,
                // SOURCE DEFECT: eclmenu.pas:762, $35F's branch is empty
                // and returns ReadGbvm's uninitialized result. C# requires
                // a defined value, so it reads 0.
                0x035F => 0,
                // SOURCE DEFECT: eclmenu.pas:756-763, any other address
                // returns the uninitialized function result. C# requires a
                // defined result; no production script reads one, so the
                // read is rejected.
                _ => throw AddressError(address),
            };
        }

        return (address - 0xC04B) switch
        {
            // Line 767: mapState.x is a ShortInt and sign-extends.
            0 => unchecked((ushort)(sbyte)MapWindow.X),
            1 => unchecked((ushort)(sbyte)MapWindow.Y),
            // Lines 769-773: the 3D view reads the four-way facing.
            2 => ReadZone(zone0, 0x4BE6 - Zone0Base) == 0
                ? MapWindow.Facing
                : (ushort)(MapWindow.Facing / 2),
            3 => MapWindow.WallAhead,
            4 => MapWindow.Event,
            // SOURCE DEFECT: eclmenu.pas:777, $C059's branch is empty and
            // returns the uninitialized result. C# reads 0.
            0x0E => 0,
            // SOURCE DEFECT: as above, other addresses return the
            // uninitialized result; C# rejects them.
            _ => throw AddressError(address),
        };
    }

    // eclmenu.pas:WriteGbvm, lines 675-725: writes outside the four zones.
    // Any address not named is accepted and ignored.
    private void WriteOutsideZones(ushort address, ushort value)
    {
        if (address < 0xBF68)
        {
            // Lines 677-682: $FB, $FC and $B1 are ignored; $B8 and $B9 set
            // writeRegister1/2 (gdvars.pas:690-692), which nothing reads.
            if (address == 0x03DE)
            {
                SoundEffect = value;
            }

            return;
        }

        switch (address - 0xBF68)
        {
            case 0xE3:
                // Lines 688, 694 and 711 set partyMoved, the redraw request
                // consumed by CALL $AE11 (eclvm.pas:1726-1734).
                PartyMoved = true;
                // Line 689: mapState.x is a ShortInt and keeps the low byte.
                MapWindow.X = unchecked((sbyte)value);
                break;
            case 0xE4:
                PartyMoved = true;
                MapWindow.Y = unchecked((sbyte)value);
                break;
            case 0xE5:
                PartyMoved = true;
                // Lines 697-712: 4 is taken away until 0..3 remain, then
                // mapped to North, East, South or West.
                MapWindow.Facing = (byte)(value % 4 * 2);
                break;
            case 0xF1:
                FloorColorSelection = unchecked((byte)value);
                break;
            case 0xF7:
                HorizonColorSelection = unchecked((byte)value);
                break;
        }
    }
}
