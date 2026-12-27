using ModernGoldBox.Emulation.Audio;
using ModernGoldBox.Emulation.Cpu;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>
/// Runs Death Knights of Krynn's resident music driver, entry 0 of MUSIC.DAX, in the 8086 host the way MusDrv does
/// (musdrv.pas, music.pas). The image is a Borland C program of its own: it is called with Pascal stack arguments
/// (argSeg, argOfs, code) at the start of the image, with the image 256 bytes above its segment as a COM file sits behind
/// its PSP (musdrv.pas:StartDriver). Code 0 installs it with the score; the driver then finds its card by probing ports,
/// programs PIT channel 0 for about 72.8 Hz and hooks vector 1Ch. Code 1 starts song 0, and code 3 stops it and
/// unhooks the timer. The host calls the hooked vector at that rate through <see cref="Tick"/>.
/// </summary>
// PORT DEFECT: the original driver finds its card by probing whatever hardware the machine has (the game never tells it
// which, and soundMode only gates the effects and StartMusic, gameboot.pas:187-194, music.pas:50). Here the host answers
// the probes of the one card the player chose, so that the driver finds it, and nothing else.
public sealed class DeathKnightsMusicDriver
{
    /// <summary>PIT channel 0 reload the driver programs (the 00h, 40h writes at image offset 207h): 4000h.</summary>
    public const ushort TimerReload = 0x4000;

    /// <summary>The PIT input clock, in hertz.</summary>
    public const double PitClockHertz = 1_193_182.0;

    private const ushort DriverSegment = 0x2000;
    private const ushort EntryOffset = 0x100;

    /// <summary>The driver's data segment sits this many paragraphs above its code segment (image offset 5, add ax,2D1h).</summary>
    private const ushort DataParagraphs = 0x2D1;
    private const ushort ScoreSegment = 0x5000;
    private const ushort StackSegment = 0x1000;
    private const ushort RomSegment = 0xF000;
    private const ushort TimerVector = 0x1C;
    private const ushort TandyIdSegment = 0xFC00;
    private const byte TandyId = 0x21;
    private const int InstallBudget = 50_000_000;
    private const int CallBudget = 5_000_000;

    /// <summary>
    /// Instructions between timer interrupts while a driver call runs. The driver waits on its tick counter during
    /// install and start; a 4.77 MHz 8086 runs about 4,000 to 7,000 instructions in the 13.7 ms between ticks.
    /// </summary>
    // PORT DEFECT: the original waits for real PIT interrupts; here the host delivers one every this many instructions
    // while a call runs, and by the audio clock afterwards, so the driver's start-up waits are shorter than real time.
    private const int StepsPerTick = 5_000;

    private readonly RealModeMemory memory = new();
    private readonly Cpu8086 cpu;
    private readonly GatedPorts ports;

    /// <summary>musdrv.pas:StartDriver (code 0) with <paramref name="score"/> as the parameter block.</summary>
    public DeathKnightsMusicDriver(ReadOnlySpan<byte> driverImage, ReadOnlySpan<byte> score, DeathKnightsMusicCard card, IMusicDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (driverImage.Length is 0 or > 0xF000)
        {
            throw new ArgumentException("The music driver image must be between 1 and 61,440 bytes.", nameof(driverImage));
        }

        if (score.Length is 0 or > 0xF000)
        {
            throw new ArgumentException("The music score must be between 1 and 61,440 bytes.", nameof(score));
        }

        ports = new GatedPorts(card, device);
        cpu = new Cpu8086(memory, ports)
        {
            InterruptHook = ClockInterrupt,
            InterruptSource = TimerDuringCall,
        };

        memory.Load((ushort)(DriverSegment + (EntryOffset / 16)), driverImage);
        memory.Load(ScoreSegment, score);

        // The vector the driver chains to is an IRET, as BIOS leaves the user timer tick.
        memory.Write8(RomSegment, 0, 0xCF);
        memory.Write16(0, TimerVector * 4, 0);
        memory.Write16(0, (TimerVector * 4) + 2, RomSegment);
        if (card == DeathKnightsMusicCard.Tandy)
        {
            memory.Write8(TandyIdSegment, 0, TandyId);
        }

        cpu.SetSegment(Cpu8086.SS, StackSegment);
        cpu.SetRegister(Cpu8086.SP, 0xFFFE);
        Status = Call(0, 0, ScoreSegment, InstallBudget);
    }

    /// <summary>The ticks per second the driver asked of the PIT.</summary>
    public static double TicksPerSecond => PitClockHertz / TimerReload;

    /// <summary>The status the last driver call returned (GDVars.driverStatus).</summary>
    public ushort Status { get; private set; }

    public long Steps => cpu.Steps;

    /// <summary>
    /// The driver's device number after install (its data word at 22Eh): 0 PC speaker, 1 Tandy, 2 AdLib, 3 CMS. Read
    /// from the strings it matches ("psnd", "tsnd", "adlib", "cms") in the parser at image offset 311h.
    /// </summary>
    internal int DetectedDevice => memory.Read16((ushort)(DriverSegment + DataParagraphs), 0x22E);

    /// <summary>musdrv.pas:StartPlayback(0): code 1.</summary>
    public void Start() => Status = Call(1, 0, 0, CallBudget);

    /// <summary>musdrv.pas:StopHook: code 3.</summary>
    public void Stop() => Status = Call(3, 0, 0, CallBudget);

    /// <summary>One timer interrupt: what the PIT does 72.8 times a second once the driver has hooked vector 1Ch.</summary>
    public void Tick()
    {
        var offset = memory.Read16(0, TimerVector * 4);
        var segment = memory.Read16(0, (TimerVector * 4) + 2);
        Push(cpu.Flags);
        cpu.InterruptFlag = false;
        cpu.CallFar(segment, offset, CallBudget);
    }

    /// <summary>The timer interrupt, once the driver has hooked vector 1Ch away from the host's IRET.</summary>
    private byte? TimerDuringCall() =>
        cpu.Steps % StepsPerTick == 0 && memory.Read16(0, (TimerVector * 4) + 2) != RomSegment
            ? (byte)TimerVector
            : null;

    private ushort Call(ushort code, ushort argOfs, ushort argSeg, long budget)
    {
        Push(argSeg);
        Push(argOfs);
        Push(code);
        cpu.CallFar(DriverSegment, EntryOffset, budget);
        cpu.SetRegister(Cpu8086.SP, (ushort)(cpu.GetRegister(Cpu8086.SP) + 6));
        return cpu.GetRegister(Cpu8086.AX);
    }

    private void Push(ushort value)
    {
        var sp = (ushort)(cpu.GetRegister(Cpu8086.SP) - 2);
        cpu.SetRegister(Cpu8086.SP, sp);
        memory.Write16(cpu.GetSegment(Cpu8086.SS), sp, value);
    }

    /// <summary>INT 1Ah, read the BIOS clock (the driver's install notes it, image offset 1F0h): always 0.</summary>
    private static bool ClockInterrupt(byte vector, Cpu8086 machine)
    {
        if (vector != 0x1A)
        {
            return false;
        }

        machine.SetRegister(Cpu8086.CX, 0);
        machine.SetRegister(Cpu8086.DX, 0);
        machine.SetRegister(Cpu8086.AX, 0);
        return true;
    }

    /// <summary>
    /// Passes the chosen card's ports to its device and answers every other port as an empty bus (FFh), so that the
    /// driver's probes find only that card. PIT channel 0, which the driver reprograms for its tick, is the host's.
    /// </summary>
    private sealed class GatedPorts(DeathKnightsMusicCard card, IMusicDevice device) : IPortBus
    {
        private const ushort CmsBase = 0x220;
        private byte cmsLatch;

        public byte In(ushort port)
        {
            switch (card)
            {
                case DeathKnightsMusicCard.AdLib when port is 0x388 or 0x389:
                case DeathKnightsMusicCard.Tandy when port == 0xC0:
                case DeathKnightsMusicCard.PcSpeaker when port is 0x42 or 0x43 or 0x61:
                    return device.In(port);
                case DeathKnightsMusicCard.Cms when port == CmsBase + 0x0A:
                    // The Game Blaster's detection latch (the driver writes base+6 and reads it back at base+0Ah).
                    return cmsLatch;
                default:
                    return 0xFF;
            }
        }

        public void Out(ushort port, byte value)
        {
            switch (card)
            {
                case DeathKnightsMusicCard.AdLib when port is 0x388 or 0x389:
                case DeathKnightsMusicCard.Tandy when port == 0xC0:
                case DeathKnightsMusicCard.PcSpeaker when port is 0x42 or 0x61:
                    device.Out(port, value);
                    return;
                case DeathKnightsMusicCard.PcSpeaker when port == 0x43 && (value >> 6) != 0:
                    device.Out(port, value);
                    return;
                case DeathKnightsMusicCard.Cms when port == CmsBase + 6:
                    cmsLatch = value;
                    return;
                case DeathKnightsMusicCard.Cms when port is >= CmsBase and <= CmsBase + 3:
                    device.Out(port, value);
                    return;
            }
        }
    }
}
