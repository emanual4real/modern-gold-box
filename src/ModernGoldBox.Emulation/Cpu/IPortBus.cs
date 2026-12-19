namespace ModernGoldBox.Emulation.Cpu;

/// <summary>The I/O ports an emulated program reads and writes with IN and OUT.</summary>
public interface IPortBus
{
    byte In(ushort port);

    void Out(ushort port, byte value);
}
