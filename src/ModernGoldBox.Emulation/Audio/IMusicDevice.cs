using ModernGoldBox.Emulation.Cpu;

namespace ModernGoldBox.Emulation.Audio;

/// <summary>
/// Sound hardware a resident music driver programs through I/O ports, producing mono 16-bit samples at its own rate.
/// </summary>
public interface IMusicDevice : IPortBus
{
    /// <summary>Samples per second that <see cref="Generate"/> produces.</summary>
    double SampleRate { get; }

    /// <summary>Advances the hardware one sample and returns it.</summary>
    short Generate();
}
