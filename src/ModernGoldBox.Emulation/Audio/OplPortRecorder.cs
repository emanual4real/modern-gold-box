using ModernGoldBox.Emulation.Cpu;

namespace ModernGoldBox.Emulation.Audio;

/// <summary>One OPL register write and the driver tick it happened in.</summary>
public readonly record struct OplWrite(long Tick, byte Register, byte Value);

/// <summary>
/// The AdLib ports: a write to 388h latches the register number and a write to 389h stores the value in it. Each
/// stored value is recorded with the tick number the caller sets. Other ports are ignored, and every read returns
/// 00h, an idle AdLib status with no timer flags.
/// </summary>
public sealed class OplPortRecorder : IPortBus
{
    public const ushort AddressPort = 0x388;
    public const ushort DataPort = 0x389;

    private readonly List<OplWrite> writes = [];
    private byte address;

    public long CurrentTick { get; set; }

    public IReadOnlyList<OplWrite> Writes => writes;

    public byte In(ushort port) => 0;

    public void Out(ushort port, byte value)
    {
        switch (port)
        {
            case AddressPort:
                address = value;
                return;
            case DataPort:
                writes.Add(new(CurrentTick, address, value));
                return;
        }
    }

    public void Clear() => writes.Clear();
}
