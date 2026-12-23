namespace ModernGoldBox.Emulation.Cpu;

/// <summary>
/// A real-mode 8086 interpreter for running small, self-contained original routines such as resident sound drivers.
/// It has no interrupt controller, timer or BIOS: callers enter code with <see cref="CallFar"/> and the code runs
/// until it returns. Opcodes it does not implement (BCD adjustment, interrupts, HLT, WAIT and the coprocessor escapes)
/// raise <see cref="CpuFaultException"/> instead of running.
/// </summary>
public sealed class Cpu8086
{
    public const int AX = 0;
    public const int CX = 1;
    public const int DX = 2;
    public const int BX = 3;
    public const int SP = 4;
    public const int BP = 5;
    public const int SI = 6;
    public const int DI = 7;

    public const int ES = 0;
    public const int CS = 1;
    public const int SS = 2;
    public const int DS = 3;

    /// <summary>The return address <see cref="CallFar"/> pushes; reaching it ends the call.</summary>
    public const ushort ReturnSegment = 0xFFFF;

    /// <summary>The return offset <see cref="CallFar"/> pushes.</summary>
    public const ushort ReturnOffset = 0x0000;

    private readonly ushort[] registers = new ushort[8];
    private readonly ushort[] segments = new ushort[4];
    private readonly RealModeMemory memory;
    private readonly IPortBus ports;

    private int segmentOverride = -1;
    private int repeatPrefix;
    private ushort instructionSegment;
    private ushort instructionPointer;

    public Cpu8086(RealModeMemory memory, IPortBus ports)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        this.ports = ports ?? throw new ArgumentNullException(nameof(ports));
    }

    /// <summary>
    /// Handles software interrupts the host answers itself, such as BIOS services. Return true when the interrupt was
    /// handled; otherwise the interrupt is taken through the vector table, as on the real CPU.
    /// </summary>
    public Func<byte, Cpu8086, bool>? InterruptHook { get; set; }

    /// <summary>
    /// Polled between instructions of <see cref="CallFar"/> while interrupts are enabled: a vector to take, such as a
    /// timer tick the program is waiting for, or null.
    /// </summary>
    public Func<byte?>? InterruptSource { get; set; }

    public ushort IP { get; set; }

    public bool CarryFlag { get; set; }

    public bool ParityFlag { get; set; }

    public bool AuxiliaryFlag { get; set; }

    public bool ZeroFlag { get; set; }

    public bool SignFlag { get; set; }

    public bool TrapFlag { get; set; }

    public bool InterruptFlag { get; set; }

    public bool DirectionFlag { get; set; }

    public bool OverflowFlag { get; set; }

    /// <summary>Instructions executed since construction.</summary>
    public long Steps { get; private set; }

    public ushort Flags
    {
        get =>
            (ushort)(0xF002 |
                (CarryFlag ? 0x0001 : 0) |
                (ParityFlag ? 0x0004 : 0) |
                (AuxiliaryFlag ? 0x0010 : 0) |
                (ZeroFlag ? 0x0040 : 0) |
                (SignFlag ? 0x0080 : 0) |
                (TrapFlag ? 0x0100 : 0) |
                (InterruptFlag ? 0x0200 : 0) |
                (DirectionFlag ? 0x0400 : 0) |
                (OverflowFlag ? 0x0800 : 0));
        set
        {
            CarryFlag = (value & 0x0001) != 0;
            ParityFlag = (value & 0x0004) != 0;
            AuxiliaryFlag = (value & 0x0010) != 0;
            ZeroFlag = (value & 0x0040) != 0;
            SignFlag = (value & 0x0080) != 0;
            TrapFlag = (value & 0x0100) != 0;
            InterruptFlag = (value & 0x0200) != 0;
            DirectionFlag = (value & 0x0400) != 0;
            OverflowFlag = (value & 0x0800) != 0;
        }
    }

    public ushort GetRegister(int index) => registers[index];

    public void SetRegister(int index, ushort value) => registers[index] = value;

    public ushort GetSegment(int index) => segments[index];

    public void SetSegment(int index, ushort value) => segments[index] = value;

    /// <summary>Byte registers in encoding order: AL, CL, DL, BL, AH, CH, DH, BH.</summary>
    public byte GetRegister8(int index) =>
        index < 4
            ? (byte)registers[index]
            : (byte)(registers[index - 4] >> 8);

    public void SetRegister8(int index, byte value)
    {
        if (index < 4)
        {
            registers[index] = (ushort)((registers[index] & 0xFF00) | value);
        }
        else
        {
            registers[index - 4] = (ushort)((registers[index - 4] & 0x00FF) | (value << 8));
        }
    }

    /// <summary>
    /// Makes a far call to segment:offset from the current stack and runs until the routine returns to the pushed
    /// sentinel address.
    /// </summary>
    public void CallFar(ushort segment, ushort offset, long stepBudget)
    {
        Push(ReturnSegment);
        Push(ReturnOffset);
        segments[CS] = segment;
        IP = offset;
        var remaining = stepBudget;
        while (segments[CS] != ReturnSegment || IP != ReturnOffset)
        {
            if (remaining-- <= 0)
            {
                throw new CpuFaultException(
                    $"Step budget of {stepBudget} exhausted",
                    segments[CS],
                    IP);
            }

            if (InterruptFlag && InterruptSource?.Invoke() is { } vector)
            {
                Interrupt(vector);
            }

            Step();
        }
    }

    /// <summary>Executes one instruction, with its prefixes.</summary>
    public void Step()
    {
        instructionSegment = segments[CS];
        instructionPointer = IP;
        segmentOverride = -1;
        repeatPrefix = 0;
        while (true)
        {
            var opcode = Fetch8();
            switch (opcode)
            {
                case 0x26: segmentOverride = ES; continue;
                case 0x2E: segmentOverride = CS; continue;
                case 0x36: segmentOverride = SS; continue;
                case 0x3E: segmentOverride = DS; continue;
                case 0xF0: continue;
                case 0xF2 or 0xF3: repeatPrefix = opcode; continue;
                default:
                    Execute(opcode);
                    Steps++;
                    return;
            }
        }
    }

    private void Execute(byte opcode)
    {
        if (opcode < 0x40 && (opcode & 0x07) < 6)
        {
            ExecuteArithmetic(opcode);
            return;
        }

        switch (opcode)
        {
            case 0x06: Push(segments[ES]); return;
            case 0x07: segments[ES] = Pop(); return;
            case 0x0E: Push(segments[CS]); return;
            case 0x16: Push(segments[SS]); return;
            case 0x17: segments[SS] = Pop(); return;
            case 0x1E: Push(segments[DS]); return;
            case 0x1F: segments[DS] = Pop(); return;
            case >= 0x40 and <= 0x47: registers[opcode & 7] = IncDec(registers[opcode & 7], false, true); return;
            case >= 0x48 and <= 0x4F: registers[opcode & 7] = IncDec(registers[opcode & 7], true, true); return;
            case 0x54:
                // The 8086 pushes SP after decrementing it.
                Push((ushort)(registers[SP] - 2));
                return;
            case >= 0x50 and <= 0x57: Push(registers[opcode & 7]); return;
            case >= 0x58 and <= 0x5F: registers[opcode & 7] = Pop(); return;
            case >= 0x70 and <= 0x7F:
            {
                var displacement = (sbyte)Fetch8();
                if (Condition(opcode & 0x0F))
                {
                    IP = (ushort)(IP + displacement);
                }

                return;
            }

            case 0x80 or 0x82: Group1(false, false); return;
            case 0x81: Group1(true, false); return;
            case 0x83: Group1(true, true); return;
            case 0x84:
            {
                var m = DecodeModRm();
                Alu(4, Read8(m), GetRegister8(m.Reg), false);
                return;
            }

            case 0x85:
            {
                var m = DecodeModRm();
                Alu(4, Read16(m), registers[m.Reg], true);
                return;
            }

            case 0x86:
            {
                var m = DecodeModRm();
                var value = Read8(m);
                Write8(m, GetRegister8(m.Reg));
                SetRegister8(m.Reg, value);
                return;
            }

            case 0x87:
            {
                var m = DecodeModRm();
                var value = Read16(m);
                Write16(m, registers[m.Reg]);
                registers[m.Reg] = value;
                return;
            }

            case 0x88: { var m = DecodeModRm(); Write8(m, GetRegister8(m.Reg)); return; }
            case 0x89: { var m = DecodeModRm(); Write16(m, registers[m.Reg]); return; }
            case 0x8A: { var m = DecodeModRm(); SetRegister8(m.Reg, Read8(m)); return; }
            case 0x8B: { var m = DecodeModRm(); registers[m.Reg] = Read16(m); return; }
            case 0x8C: { var m = DecodeModRm(); Write16(m, segments[m.Reg & 3]); return; }
            case 0x8D:
            {
                var m = DecodeModRm();
                if (m.IsRegister)
                {
                    throw Fault("LEA with a register operand");
                }

                registers[m.Reg] = m.Offset;
                return;
            }

            case 0x8E: { var m = DecodeModRm(); segments[m.Reg & 3] = Read16(m); return; }
            case 0x8F: { var m = DecodeModRm(); Write16(m, Pop()); return; }
            case 0x90: return;
            case >= 0x91 and <= 0x97:
            {
                var value = registers[AX];
                registers[AX] = registers[opcode & 7];
                registers[opcode & 7] = value;
                return;
            }

            case 0x98: registers[AX] = (ushort)(sbyte)GetRegister8(0); return;
            case 0x99: registers[DX] = (registers[AX] & 0x8000) != 0 ? (ushort)0xFFFF : (ushort)0; return;
            case 0x9A:
            {
                var offset = Fetch16();
                var segment = Fetch16();
                Push(segments[CS]);
                Push(IP);
                segments[CS] = segment;
                IP = offset;
                return;
            }

            case 0x9C: Push(Flags); return;
            case 0x9D: Flags = Pop(); return;
            case 0x9E: Flags = (ushort)((Flags & 0xFF00) | GetRegister8(4)); return;
            case 0x9F: SetRegister8(4, (byte)Flags); return;
            case 0xA0: SetRegister8(0, memory.Read8(DataSegment(), Fetch16())); return;
            case 0xA1: registers[AX] = memory.Read16(DataSegment(), Fetch16()); return;
            case 0xA2: memory.Write8(DataSegment(), Fetch16(), GetRegister8(0)); return;
            case 0xA3: memory.Write16(DataSegment(), Fetch16(), registers[AX]); return;
            case >= 0xA4 and <= 0xA7 or >= 0xAA and <= 0xAF: StringOperation(opcode); return;
            case 0xA8: Alu(4, GetRegister8(0), Fetch8(), false); return;
            case 0xA9: Alu(4, registers[AX], Fetch16(), true); return;
            case >= 0xB0 and <= 0xB7: SetRegister8(opcode & 7, Fetch8()); return;
            case >= 0xB8 and <= 0xBF: registers[opcode & 7] = Fetch16(); return;
            case 0xC2:
            {
                var release = Fetch16();
                IP = Pop();
                registers[SP] = (ushort)(registers[SP] + release);
                return;
            }

            case 0xC3: IP = Pop(); return;
            case 0xC4 or 0xC5:
            {
                var m = DecodeModRm();
                if (m.IsRegister)
                {
                    throw Fault("LES/LDS with a register operand");
                }

                registers[m.Reg] = memory.Read16(m.Segment, m.Offset);
                segments[opcode == 0xC4 ? ES : DS] = memory.Read16(m.Segment, (ushort)(m.Offset + 2));
                return;
            }

            case 0xC6: { var m = DecodeModRm(); Write8(m, Fetch8()); return; }
            case 0xC7: { var m = DecodeModRm(); Write16(m, Fetch16()); return; }
            case 0xCA:
            {
                var release = Fetch16();
                IP = Pop();
                segments[CS] = Pop();
                registers[SP] = (ushort)(registers[SP] + release);
                return;
            }

            case 0xCB:
                IP = Pop();
                segments[CS] = Pop();
                return;
            case 0xCD: Interrupt(Fetch8()); return;
            case 0xCF:
                IP = Pop();
                segments[CS] = Pop();
                Flags = Pop();
                return;
            case 0xD0: Group2(false, 1); return;
            case 0xD1: Group2(true, 1); return;
            case 0xD2: Group2(false, GetRegister8(1)); return;
            case 0xD3: Group2(true, GetRegister8(1)); return;
            case 0xD7:
                SetRegister8(
                    0,
                    memory.Read8(DataSegment(), (ushort)(registers[BX] + GetRegister8(0))));
                return;
            case >= 0xE0 and <= 0xE2:
            {
                var displacement = (sbyte)Fetch8();
                registers[CX]--;
                var taken = registers[CX] != 0 && opcode switch
                {
                    0xE0 => !ZeroFlag,
                    0xE1 => ZeroFlag,
                    _ => true,
                };
                if (taken)
                {
                    IP = (ushort)(IP + displacement);
                }

                return;
            }

            case 0xE3:
            {
                var displacement = (sbyte)Fetch8();
                if (registers[CX] == 0)
                {
                    IP = (ushort)(IP + displacement);
                }

                return;
            }

            case 0xE4: SetRegister8(0, ports.In(Fetch8())); return;
            case 0xE5: registers[AX] = In16(Fetch8()); return;
            case 0xE6: ports.Out(Fetch8(), GetRegister8(0)); return;
            case 0xE7: Out16(Fetch8(), registers[AX]); return;
            case 0xE8:
            {
                var displacement = Fetch16();
                Push(IP);
                IP = (ushort)(IP + displacement);
                return;
            }

            case 0xE9:
            {
                var displacement = Fetch16();
                IP = (ushort)(IP + displacement);
                return;
            }

            case 0xEA:
            {
                var offset = Fetch16();
                segments[CS] = Fetch16();
                IP = offset;
                return;
            }

            case 0xEB:
            {
                var displacement = (sbyte)Fetch8();
                IP = (ushort)(IP + displacement);
                return;
            }

            case 0xEC: SetRegister8(0, ports.In(registers[DX])); return;
            case 0xED: registers[AX] = In16(registers[DX]); return;
            case 0xEE: ports.Out(registers[DX], GetRegister8(0)); return;
            case 0xEF: Out16(registers[DX], registers[AX]); return;
            case 0xF5: CarryFlag = !CarryFlag; return;
            case 0xF6: Group3(false); return;
            case 0xF7: Group3(true); return;
            case 0xF8: CarryFlag = false; return;
            case 0xF9: CarryFlag = true; return;
            case 0xFA: InterruptFlag = false; return;
            case 0xFB: InterruptFlag = true; return;
            case 0xFC: DirectionFlag = false; return;
            case 0xFD: DirectionFlag = true; return;
            case 0xFE: Group4(); return;
            case 0xFF: Group5(); return;
            default:
                throw Fault($"Unsupported opcode {opcode:X2}");
        }
    }

    private void ExecuteArithmetic(byte opcode)
    {
        var operation = (opcode >> 3) & 7;
        switch (opcode & 7)
        {
            case 0:
            {
                var m = DecodeModRm();
                var result = Alu(operation, Read8(m), GetRegister8(m.Reg), false);
                if (operation != 7)
                {
                    Write8(m, (byte)result);
                }

                return;
            }

            case 1:
            {
                var m = DecodeModRm();
                var result = Alu(operation, Read16(m), registers[m.Reg], true);
                if (operation != 7)
                {
                    Write16(m, (ushort)result);
                }

                return;
            }

            case 2:
            {
                var m = DecodeModRm();
                var result = Alu(operation, GetRegister8(m.Reg), Read8(m), false);
                if (operation != 7)
                {
                    SetRegister8(m.Reg, (byte)result);
                }

                return;
            }

            case 3:
            {
                var m = DecodeModRm();
                var result = Alu(operation, registers[m.Reg], Read16(m), true);
                if (operation != 7)
                {
                    registers[m.Reg] = (ushort)result;
                }

                return;
            }

            case 4:
            {
                var result = Alu(operation, GetRegister8(0), Fetch8(), false);
                if (operation != 7)
                {
                    SetRegister8(0, (byte)result);
                }

                return;
            }

            default:
            {
                var result = Alu(operation, registers[AX], Fetch16(), true);
                if (operation != 7)
                {
                    registers[AX] = (ushort)result;
                }

                return;
            }
        }
    }

    private void Group1(bool word, bool signExtendedByte)
    {
        var m = DecodeModRm();
        if (word)
        {
            var operand = Read16(m);
            var immediate = signExtendedByte ? (ushort)(sbyte)Fetch8() : Fetch16();
            var result = Alu(m.Reg, operand, immediate, true);
            if (m.Reg != 7)
            {
                Write16(m, (ushort)result);
            }
        }
        else
        {
            var operand = Read8(m);
            var result = Alu(m.Reg, operand, Fetch8(), false);
            if (m.Reg != 7)
            {
                Write8(m, (byte)result);
            }
        }
    }

    private void Group2(bool word, int count)
    {
        var m = DecodeModRm();
        if (word)
        {
            Write16(m, (ushort)Shift(m.Reg, Read16(m), count, true));
        }
        else
        {
            Write8(m, (byte)Shift(m.Reg, Read8(m), count, false));
        }
    }

    private void Group3(bool word)
    {
        var m = DecodeModRm();
        var mask = word ? 0xFFFF : 0xFF;
        var value = word ? Read16(m) : Read8(m);
        switch (m.Reg)
        {
            case 0 or 1:
                Alu(4, value, word ? Fetch16() : Fetch8(), word);
                return;
            case 2:
                WriteOperand(m, ~value & mask, word);
                return;
            case 3:
                WriteOperand(m, Alu(5, 0, value, word), word);
                return;
            case 4:
                if (word)
                {
                    var product = (uint)registers[AX] * (uint)value;
                    registers[AX] = (ushort)product;
                    registers[DX] = (ushort)(product >> 16);
                    CarryFlag = OverflowFlag = registers[DX] != 0;
                }
                else
                {
                    var product = GetRegister8(0) * value;
                    registers[AX] = (ushort)product;
                    CarryFlag = OverflowFlag = (product & 0xFF00) != 0;
                }

                return;
            case 5:
                if (word)
                {
                    var product = (short)registers[AX] * (short)value;
                    registers[AX] = (ushort)product;
                    registers[DX] = (ushort)(product >> 16);
                    CarryFlag = OverflowFlag = product != (short)product;
                }
                else
                {
                    var product = (sbyte)GetRegister8(0) * (sbyte)(byte)value;
                    registers[AX] = (ushort)product;
                    CarryFlag = OverflowFlag = product != (sbyte)product;
                }

                return;
            case 6:
                if (word)
                {
                    var dividend = ((uint)registers[DX] << 16) | registers[AX];
                    if (value == 0 || dividend / (uint)value > 0xFFFF)
                    {
                        throw Fault("Divide error");
                    }

                    registers[AX] = (ushort)(dividend / (uint)value);
                    registers[DX] = (ushort)(dividend % (uint)value);
                }
                else
                {
                    var dividend = (int)registers[AX];
                    if (value == 0 || dividend / value > 0xFF)
                    {
                        throw Fault("Divide error");
                    }

                    SetRegister8(0, (byte)(dividend / value));
                    SetRegister8(4, (byte)(dividend % value));
                }

                return;
            default:
                if (word)
                {
                    var dividend = (int)(((uint)registers[DX] << 16) | registers[AX]);
                    var divisor = (int)(short)value;
                    // The 8086 also faults on the most negative quotient, which later processors accept.
                    if (divisor == 0 || dividend / divisor is > 0x7FFF or < -0x7FFF)
                    {
                        throw Fault("Divide error");
                    }

                    registers[AX] = (ushort)(dividend / divisor);
                    registers[DX] = (ushort)(dividend % divisor);
                }
                else
                {
                    var dividend = (int)(short)registers[AX];
                    var divisor = (int)(sbyte)(byte)value;
                    if (divisor == 0 || dividend / divisor is > 0x7F or < -0x7F)
                    {
                        throw Fault("Divide error");
                    }

                    SetRegister8(0, (byte)(dividend / divisor));
                    SetRegister8(4, (byte)(dividend % divisor));
                }

                return;
        }
    }

    private void Group4()
    {
        var m = DecodeModRm();
        switch (m.Reg)
        {
            case 0: Write8(m, (byte)IncDec(Read8(m), false, false)); return;
            case 1: Write8(m, (byte)IncDec(Read8(m), true, false)); return;
            default: throw Fault($"Unsupported FE /{m.Reg}");
        }
    }

    private void Group5()
    {
        var m = DecodeModRm();
        switch (m.Reg)
        {
            case 0: Write16(m, IncDec(Read16(m), false, true)); return;
            case 1: Write16(m, IncDec(Read16(m), true, true)); return;
            case 2:
            {
                var target = Read16(m);
                Push(IP);
                IP = target;
                return;
            }

            case 3:
            {
                var (segment, offset) = ReadFarPointer(m);
                Push(segments[CS]);
                Push(IP);
                segments[CS] = segment;
                IP = offset;
                return;
            }

            case 4: IP = Read16(m); return;
            case 5:
            {
                var (segment, offset) = ReadFarPointer(m);
                segments[CS] = segment;
                IP = offset;
                return;
            }

            case 6: Push(Read16(m)); return;
            default: throw Fault("Unsupported FF /7");
        }
    }

    private (ushort Segment, ushort Offset) ReadFarPointer(ModRm m)
    {
        if (m.IsRegister)
        {
            throw Fault("Far pointer in a register");
        }

        return (
            memory.Read16(m.Segment, (ushort)(m.Offset + 2)),
            memory.Read16(m.Segment, m.Offset));
    }

    private void StringOperation(byte opcode)
    {
        var word = (opcode & 1) != 0;
        var step = (word ? 2 : 1) * (DirectionFlag ? -1 : 1);
        var compares = opcode is 0xA6 or 0xA7 or 0xAE or 0xAF;
        while (true)
        {
            if (repeatPrefix != 0 && registers[CX] == 0)
            {
                return;
            }

            switch (opcode & 0xFE)
            {
                case 0xA4:
                    if (word)
                    {
                        memory.Write16(segments[ES], registers[DI], memory.Read16(DataSegment(), registers[SI]));
                    }
                    else
                    {
                        memory.Write8(segments[ES], registers[DI], memory.Read8(DataSegment(), registers[SI]));
                    }

                    registers[SI] = (ushort)(registers[SI] + step);
                    registers[DI] = (ushort)(registers[DI] + step);
                    break;
                case 0xA6:
                    Alu(
                        7,
                        word ? memory.Read16(DataSegment(), registers[SI]) : memory.Read8(DataSegment(), registers[SI]),
                        word ? memory.Read16(segments[ES], registers[DI]) : memory.Read8(segments[ES], registers[DI]),
                        word);
                    registers[SI] = (ushort)(registers[SI] + step);
                    registers[DI] = (ushort)(registers[DI] + step);
                    break;
                case 0xAA:
                    if (word)
                    {
                        memory.Write16(segments[ES], registers[DI], registers[AX]);
                    }
                    else
                    {
                        memory.Write8(segments[ES], registers[DI], GetRegister8(0));
                    }

                    registers[DI] = (ushort)(registers[DI] + step);
                    break;
                case 0xAC:
                    if (word)
                    {
                        registers[AX] = memory.Read16(DataSegment(), registers[SI]);
                    }
                    else
                    {
                        SetRegister8(0, memory.Read8(DataSegment(), registers[SI]));
                    }

                    registers[SI] = (ushort)(registers[SI] + step);
                    break;
                default:
                    Alu(
                        7,
                        word ? registers[AX] : GetRegister8(0),
                        word ? memory.Read16(segments[ES], registers[DI]) : memory.Read8(segments[ES], registers[DI]),
                        word);
                    registers[DI] = (ushort)(registers[DI] + step);
                    break;
            }

            if (repeatPrefix == 0)
            {
                return;
            }

            registers[CX]--;
            if (compares &&
                ((repeatPrefix == 0xF3 && !ZeroFlag) ||
                    (repeatPrefix == 0xF2 && ZeroFlag)))
            {
                return;
            }
        }
    }

    private int Alu(int operation, int a, int b, bool word)
    {
        var mask = word ? 0xFFFF : 0xFF;
        var sign = word ? 0x8000 : 0x80;
        int result;
        switch (operation)
        {
            case 0 or 2:
            {
                var carry = operation == 2 && CarryFlag ? 1 : 0;
                result = a + b + carry;
                CarryFlag = result > mask;
                OverflowFlag = ((a ^ result) & (b ^ result) & sign) != 0;
                AuxiliaryFlag = ((a ^ b ^ result) & 0x10) != 0;
                break;
            }

            case 3 or 5 or 7:
            {
                var borrow = operation == 3 && CarryFlag ? 1 : 0;
                result = a - b - borrow;
                CarryFlag = a < b + borrow;
                OverflowFlag = ((a ^ b) & (a ^ result) & sign) != 0;
                AuxiliaryFlag = ((a ^ b ^ result) & 0x10) != 0;
                break;
            }

            default:
                result = operation switch
                {
                    1 => a | b,
                    4 => a & b,
                    _ => a ^ b,
                };
                CarryFlag = false;
                OverflowFlag = false;
                AuxiliaryFlag = false;
                break;
        }

        result &= mask;
        SetSignZeroParity(result, word);
        return result;
    }

    private ushort IncDec(int value, bool decrement, bool word)
    {
        var carry = CarryFlag;
        var result = Alu(decrement ? 5 : 0, value, 1, word);
        CarryFlag = carry;
        return (ushort)result;
    }

    private int Shift(int operation, int value, int count, bool word)
    {
        if (count == 0)
        {
            return value;
        }

        var mask = word ? 0xFFFF : 0xFF;
        var sign = word ? 0x8000 : 0x80;
        var previous = value;
        for (var index = 0; index < count; index++)
        {
            previous = value;
            switch (operation)
            {
                case 0:
                    CarryFlag = (value & sign) != 0;
                    value = ((value << 1) | (CarryFlag ? 1 : 0)) & mask;
                    break;
                case 1:
                    CarryFlag = (value & 1) != 0;
                    value = (value >> 1) | (CarryFlag ? sign : 0);
                    break;
                case 2:
                {
                    var carry = (value & sign) != 0;
                    value = ((value << 1) | (CarryFlag ? 1 : 0)) & mask;
                    CarryFlag = carry;
                    break;
                }

                case 3:
                {
                    var carry = (value & 1) != 0;
                    value = (value >> 1) | (CarryFlag ? sign : 0);
                    CarryFlag = carry;
                    break;
                }

                case 4 or 6:
                    CarryFlag = (value & sign) != 0;
                    value = (value << 1) & mask;
                    break;
                case 5:
                    CarryFlag = (value & 1) != 0;
                    value >>= 1;
                    break;
                default:
                    CarryFlag = (value & 1) != 0;
                    value = (value >> 1) | (value & sign);
                    break;
            }
        }

        var top = (value & sign) != 0;
        OverflowFlag = operation switch
        {
            0 or 2 or 4 or 6 => top != CarryFlag,
            1 or 3 => top != ((value & (sign >> 1)) != 0),
            5 => (previous & sign) != 0,
            _ => false,
        };
        if (operation >= 4)
        {
            AuxiliaryFlag = false;
            SetSignZeroParity(value, word);
        }

        return value;
    }

    private void SetSignZeroParity(int result, bool word)
    {
        ZeroFlag = result == 0;
        SignFlag = (result & (word ? 0x8000 : 0x80)) != 0;
        ParityFlag = (System.Numerics.BitOperations.PopCount((uint)(result & 0xFF)) & 1) == 0;
    }

    private bool Condition(int code)
    {
        var result = (code >> 1) switch
        {
            0 => OverflowFlag,
            1 => CarryFlag,
            2 => ZeroFlag,
            3 => CarryFlag || ZeroFlag,
            4 => SignFlag,
            5 => ParityFlag,
            6 => SignFlag != OverflowFlag,
            _ => ZeroFlag || SignFlag != OverflowFlag,
        };
        return (code & 1) == 0 ? result : !result;
    }

    private ModRm DecodeModRm()
    {
        var value = Fetch8();
        var mode = value >> 6;
        var m = new ModRm
        {
            Reg = (value >> 3) & 7,
            Rm = value & 7,
            IsRegister = mode == 3,
        };
        if (m.IsRegister)
        {
            return m;
        }

        var displacement = mode switch
        {
            1 => (sbyte)Fetch8(),
            2 => (short)Fetch16(),
            _ => 0,
        };
        var defaultSegment = DS;
        int address;
        switch (m.Rm)
        {
            case 0: address = registers[BX] + registers[SI]; break;
            case 1: address = registers[BX] + registers[DI]; break;
            case 2: address = registers[BP] + registers[SI]; defaultSegment = SS; break;
            case 3: address = registers[BP] + registers[DI]; defaultSegment = SS; break;
            case 4: address = registers[SI]; break;
            case 5: address = registers[DI]; break;
            case 6:
                if (mode == 0)
                {
                    address = Fetch16();
                }
                else
                {
                    address = registers[BP];
                    defaultSegment = SS;
                }

                break;
            default: address = registers[BX]; break;
        }

        m.Offset = (ushort)(address + displacement);
        m.Segment = segments[segmentOverride >= 0 ? segmentOverride : defaultSegment];
        return m;
    }

    private byte Read8(ModRm m) =>
        m.IsRegister ? GetRegister8(m.Rm) : memory.Read8(m.Segment, m.Offset);

    private ushort Read16(ModRm m) =>
        m.IsRegister ? registers[m.Rm] : memory.Read16(m.Segment, m.Offset);

    private void Write8(ModRm m, byte value)
    {
        if (m.IsRegister)
        {
            SetRegister8(m.Rm, value);
        }
        else
        {
            memory.Write8(m.Segment, m.Offset, value);
        }
    }

    private void Write16(ModRm m, ushort value)
    {
        if (m.IsRegister)
        {
            registers[m.Rm] = value;
        }
        else
        {
            memory.Write16(m.Segment, m.Offset, value);
        }
    }

    private void WriteOperand(ModRm m, int value, bool word)
    {
        if (word)
        {
            Write16(m, (ushort)value);
        }
        else
        {
            Write8(m, (byte)value);
        }
    }

    private ushort DataSegment() =>
        segments[segmentOverride >= 0 ? segmentOverride : DS];

    private ushort In16(ushort port) =>
        (ushort)(ports.In(port) | (ports.In((ushort)(port + 1)) << 8));

    private void Out16(ushort port, ushort value)
    {
        ports.Out(port, (byte)value);
        ports.Out((ushort)(port + 1), (byte)(value >> 8));
    }

    private byte Fetch8() => memory.Read8(segments[CS], IP++);

    private ushort Fetch16()
    {
        var value = memory.Read16(segments[CS], IP);
        IP += 2;
        return value;
    }

    /// <summary>
    /// Takes interrupt <paramref name="vector"/>: the host's <see cref="InterruptHook"/> first, otherwise the real-mode
    /// sequence of pushing the flags, CS and IP, clearing IF and TF, and jumping through the vector table at 0000:n*4.
    /// </summary>
    public void Interrupt(byte vector)
    {
        if (InterruptHook?.Invoke(vector, this) == true)
        {
            return;
        }

        Push(Flags);
        Push(segments[CS]);
        Push(IP);
        InterruptFlag = false;
        TrapFlag = false;
        IP = memory.Read16(0, (ushort)(vector * 4));
        segments[CS] = memory.Read16(0, (ushort)((vector * 4) + 2));
    }

    private void Push(ushort value)
    {
        registers[SP] -= 2;
        memory.Write16(segments[SS], registers[SP], value);
    }

    private ushort Pop()
    {
        var value = memory.Read16(segments[SS], registers[SP]);
        registers[SP] += 2;
        return value;
    }

    private CpuFaultException Fault(string message) =>
        new(message, instructionSegment, instructionPointer);

    private struct ModRm
    {
        public int Reg;
        public int Rm;
        public bool IsRegister;
        public ushort Segment;
        public ushort Offset;
    }
}
