namespace ModernGoldBox.Emulation.Audio.Opl;

/// <summary>An AdLib card: a <see cref="Ym3812"/> behind ports 388h and 389h.</summary>
public sealed class AdLibDevice : IMusicDevice
{
    private readonly Ym3812 chip = new();
    private readonly AdLibPortBus ports;

    public AdLibDevice() => ports = new AdLibPortBus(chip);

    public double SampleRate => chip.SampleRate;

    public byte In(ushort port) => ports.In(port);

    public void Out(ushort port, byte value) => ports.Out(port, value);

    public short Generate() => chip.Generate();
}
