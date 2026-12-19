using ModernGoldBox.Emulation.Cpu;

namespace ModernGoldBox.Emulation.Audio.Opl;

/// <summary>The AdLib card's two ports: 388h selects an OPL2 register and reads status, 389h writes the value.</summary>
public sealed class AdLibPortBus(Ym3812 chip) : IPortBus
{
    public const ushort AddressPort = 0x388;
    public const ushort DataPort = 0x389;

    private readonly Ym3812 chip = chip ?? throw new ArgumentNullException(nameof(chip));

    public byte In(ushort port) => port == AddressPort ? chip.ReadStatus() : (byte)0xFF;

    public void Out(ushort port, byte value)
    {
        switch (port)
        {
            case AddressPort:
                chip.WriteAddress(value);
                return;
            case DataPort:
                chip.WriteData(value);
                return;
        }
    }
}
