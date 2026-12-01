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

    private readonly ushort[] zone0 = new ushort[Zone0Top - Zone0Base + 1];
    private readonly ushort[] zone1 = new ushort[Zone1Top - Zone1Base + 1];
    private readonly ushort[] zone2 = new ushort[Zone2Top - Zone2Base + 1];
    private readonly byte[] zone3 = new byte[Zone3Top - Zone3Base + 1];

    public ushort ReadWord(ushort address) =>
        GetBank(address) switch
        {
            GbvmBank.Zone0 => zone0[address - Zone0Base],
            GbvmBank.Zone1 => zone1[address - Zone1Base],
            GbvmBank.Zone2 => zone2[address - Zone2Base],
            GbvmBank.Script => zone3[address - Zone3Base],
            _ => throw AddressError(address),
        };

    public void WriteWord(ushort address, ushort value)
    {
        switch (GetBank(address))
        {
            case GbvmBank.Zone0:
                zone0[address - Zone0Base] = value;
                break;
            case GbvmBank.Zone1:
                zone1[address - Zone1Base] = value;
                break;
            case GbvmBank.Zone2:
                zone2[address - Zone2Base] = value;
                break;
            case GbvmBank.Script:
                zone3[address - Zone3Base] = checked((byte)value);
                break;
            default:
                throw AddressError(address);
        }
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
}
