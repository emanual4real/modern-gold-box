using ModernGoldBox.Emulation.Cpu;

namespace ModernGoldBox.Emulation.Audio;

/// <summary>
/// Runs an original resident music driver, as loaded from MIDI.DAX, the way the SndLoad unit drives it
/// (sndload.pas, sndload.asm): the driver sits at offset 0 of its own segment, each sound at offset 0 of its slot's
/// segment, and every call is a far call to the driver's offset 0 with the function number in AH: 0 runs one timer
/// tick, 1 starts the sound whose segment is in CX, 2 stops playback.
/// </summary>
public sealed class ResidentSoundDriver
{
    /// <summary>The PIT channel 0 reload InstallTimer programs (sndload.asm:44-48).</summary>
    public const ushort TimerReload = 0x5555;

    /// <summary>The 8253/8254 PIT input clock, in hertz.</summary>
    public const double PitClockHertz = 1_193_182.0;

    public const byte FirstSlot = 2;

    public const byte LastSlot = 15;

    /// <summary>The largest sound a slot holds; see the PORT DEFECT in <see cref="LoadSound"/>.</summary>
    public const int MaximumSoundLength = (SlotParagraphs * 16) - 16;

    private const ushort StackSegment = 0x1000;
    private const ushort DataSegment = 0x0800;
    private const ushort DriverSegment = 0x2000;
    private const ushort FirstSlotSegment = 0x3000;
    private const ushort SlotParagraphs = 0x0C00;

    private readonly RealModeMemory memory = new();
    private readonly Cpu8086 cpu;
    private readonly bool[] loaded = new bool[LastSlot + 1];
    private readonly long stepBudget;

    /// <summary>
    /// LoadMidiDriver (sndload.pas:57-73): places the driver at offset 0 of its segment and clears the sound slots.
    /// </summary>
    public ResidentSoundDriver(
        ReadOnlySpan<byte> driver,
        IPortBus ports,
        long stepBudget = 2_000_000)
    {
        ArgumentNullException.ThrowIfNull(ports);
        if (driver.Length is 0 or > 0xFFF0)
        {
            throw new ArgumentException(
                "A resident driver must be between 1 and 65,520 bytes.",
                nameof(driver));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepBudget);
        this.stepBudget = stepBudget;
        cpu = new(memory, ports);
        cpu.SetSegment(Cpu8086.SS, StackSegment);
        cpu.SetRegister(Cpu8086.SP, 0xFFFE);
        // PORT DEFECT: sndload.pas:63-71 leaves whatever the heap held after the driver's last byte; here the
        // driver's segment is otherwise zero.
        memory.ClearSegment(DriverSegment);
        memory.Load(DriverSegment, driver);
    }

    /// <summary>The PIT rate at which <see cref="Tick"/> must be called: about 54.62 Hz.</summary>
    public static double TicksPerSecond => PitClockHertz / TimerReload;

    /// <summary>Total emulated instructions, for diagnostics.</summary>
    public long Steps => cpu.Steps;

    /// <summary>
    /// LoadSound (sndload.pas:85-104): places a sound chunk at offset 0 of the slot's segment, with zeroes after it.
    /// </summary>
    public void LoadSound(byte slot, ReadOnlySpan<byte> sound)
    {
        CheckSlot(slot);
        // PORT DEFECT: sndload.pas:94-95 allocates exactly payloadSize + 16 bytes on the heap, so any chunk up to
        // 65,519 bytes loads; here each slot has a fixed 48 KiB segment and a larger chunk is refused.
        if (sound.Length > MaximumSoundLength)
        {
            throw new ArgumentException(
                $"A sound chunk may be at most {MaximumSoundLength} bytes.",
                nameof(sound));
        }

        var segment = SlotSegment(slot);
        for (var offset = 0; offset < SlotParagraphs * 16; offset++)
        {
            memory.Write8(segment, (ushort)offset, 0);
        }

        memory.Load(segment, sound);
        loaded[slot] = true;
    }

    /// <summary>PlaySound (sndload.pas:106-110) and DriverDispatch (sndload.asm:79-86): function 1 with the slot's
    /// segment in CX. An empty slot does nothing.</summary>
    public void PlaySound(byte slot)
    {
        CheckSlot(slot);
        if (!loaded[slot])
        {
            return;
        }

        Call(1, SlotSegment(slot));
    }

    /// <summary>
    /// One pass of timerHandler (sndload.asm:96-117): function 0. The caller supplies the timer.
    /// </summary>
    // PORT DEFECT: InstallTimer and UninstallTimer (sndload.asm:28-77) hook INT 8 and reprogram the PIT; here the
    // caller invokes Tick at TicksPerSecond and the BIOS clock chaining (sndload.asm:118-130) does not exist. Because
    // calls are never concurrent, the re-entry guard inDriverTick (sndload.asm:108-117) is not needed.
    public void Tick() => Call(0, cpu.GetRegister(Cpu8086.CX));

    /// <summary>DriverCommand (sndload.asm:89-92): function 2, stop.</summary>
    public void Stop() => Call(2, cpu.GetRegister(Cpu8086.CX));

    /// <summary>ShutdownSound (sndload.pas:75-83): forgets every loaded sound.</summary>
    public void Shutdown() => Array.Clear(loaded);

    private void Call(byte function, ushort cx)
    {
        cpu.SetRegister(Cpu8086.AX, (ushort)(function << 8));
        cpu.SetRegister(Cpu8086.CX, cx);
        cpu.SetSegment(Cpu8086.DS, DataSegment);
        cpu.SetSegment(Cpu8086.ES, DataSegment);
        cpu.CallFar(DriverSegment, 0, stepBudget);
    }

    private static ushort SlotSegment(byte slot) =>
        (ushort)(FirstSlotSegment + ((slot - FirstSlot) * SlotParagraphs));

    private static void CheckSlot(byte slot)
    {
        if (slot is < FirstSlot or > LastSlot)
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                slot,
                $"Sound slots are {FirstSlot} to {LastSlot}.");
        }
    }
}
