using DeathKnightsOfKrynn.Core.Camp;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>The clock and the moons as zone0 keeps them (types.pas:TZone0.clock; ClockDisplay's moon counters and phases).</summary>
public sealed class ZoneClock(ScriptMemory memory) : IClockBacking
{
    private const ushort ClockAddress = 0x4BC6;
    private const ushort MoonPhaseAddress = 0x4CF9;
    private const ushort MoonCounterAddress = 0x4CFC;

    public byte Read(int slot) => memory[Address(slot)];

    public void Write(int slot, byte value) => memory[Address(slot)] = value;

    private static ushort Address(int slot) => slot switch
    {
        < 7 => (ushort)(ClockAddress + slot),
        < 10 => (ushort)(MoonCounterAddress + slot - 7),
        _ => (ushort)(MoonPhaseAddress + slot - 10),
    };
}
