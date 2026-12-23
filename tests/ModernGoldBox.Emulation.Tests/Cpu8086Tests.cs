using ModernGoldBox.Emulation.Cpu;

namespace ModernGoldBox.Emulation.Tests;

public sealed class Cpu8086Tests
{
    private const ushort CodeSegment = 0x1000;

    [Fact]
    public void AddSetsOverflowAndSignWithoutCarry()
    {
        // mov al,7Fh; add al,1; retf
        var cpu = Run(out _, [0xB0, 0x7F, 0x04, 0x01, 0xCB]);

        Assert.Equal(0x80, cpu.GetRegister8(0));
        Assert.True(cpu.OverflowFlag);
        Assert.True(cpu.SignFlag);
        Assert.False(cpu.CarryFlag);
        Assert.False(cpu.ZeroFlag);
    }

    [Fact]
    public void SubtractBelowZeroBorrows()
    {
        // mov al,0; sub al,1; retf
        var cpu = Run(out _, [0xB0, 0x00, 0x2C, 0x01, 0xCB]);

        Assert.Equal(0xFF, cpu.GetRegister8(0));
        Assert.True(cpu.CarryFlag);
        Assert.False(cpu.OverflowFlag);
    }

    [Fact]
    public void ShiftRightThroughCarryChainsAcrossRegisters()
    {
        // The 24-bit DL:AX shift the AdLib driver uses for pitch bend: mov dl,1; mov ax,0; shr dl,1; rcr ax,1; retf
        var cpu = Run(out _, [0xB2, 0x01, 0xB8, 0x00, 0x00, 0xD0, 0xEA, 0xD1, 0xD8, 0xCB]);

        Assert.Equal(0x00, cpu.GetRegister8(2));
        Assert.Equal(0x8000, cpu.GetRegister(Cpu8086.AX));
        Assert.False(cpu.CarryFlag);
    }

    [Fact]
    public void WordMultiplyFillsDxAndSetsCarry()
    {
        // mov ax,1234h; mov dx,0100h; mul dx; retf
        var cpu = Run(out _, [0xB8, 0x34, 0x12, 0xBA, 0x00, 0x01, 0xF7, 0xE2, 0xCB]);

        Assert.Equal(0x3400, cpu.GetRegister(Cpu8086.AX));
        Assert.Equal(0x0012, cpu.GetRegister(Cpu8086.DX));
        Assert.True(cpu.CarryFlag);
        Assert.True(cpu.OverflowFlag);
    }

    [Fact]
    public void WordDivideLeavesQuotientAndRemainder()
    {
        // mov dx,0; mov ax,100; mov cx,7; div cx; retf
        var cpu = Run(out _, [0xBA, 0x00, 0x00, 0xB8, 0x64, 0x00, 0xB9, 0x07, 0x00, 0xF7, 0xF1, 0xCB]);

        Assert.Equal(14, cpu.GetRegister(Cpu8086.AX));
        Assert.Equal(2, cpu.GetRegister(Cpu8086.DX));
    }

    [Fact]
    public void DivideByZeroFaultsAtTheInstruction()
    {
        // mov cx,0; div cx
        var fault = Assert.Throws<CpuFaultException>(() => Run(out _, [0xB9, 0x00, 0x00, 0xF7, 0xF1, 0xCB]));

        Assert.Equal(CodeSegment, fault.CodeSegment);
        Assert.Equal(0x0003, fault.InstructionPointer);
    }

    [Fact]
    public void IndirectNearCallThroughATableReturns()
    {
        // push cs; pop ds; mov bx,0; call [bx+20h]; retf ... 20h: dw 30h ... 30h: mov ax,42; ret
        var code = new byte[0x34];
        new byte[] { 0x0E, 0x1F, 0xBB, 0x00, 0x00, 0xFF, 0x97, 0x20, 0x00, 0xCB }.CopyTo(code, 0);
        code[0x20] = 0x30;
        new byte[] { 0xB8, 0x2A, 0x00, 0xC3 }.CopyTo(code, 0x30);

        var cpu = Run(out _, code);

        Assert.Equal(42, cpu.GetRegister(Cpu8086.AX));
        Assert.Equal(0xFFFE, cpu.GetRegister(Cpu8086.SP));
    }

    [Fact]
    public void LoopRunsCxTimes()
    {
        // mov cx,5; xor ax,ax; inc ax; loop -3; retf
        var cpu = Run(out _, [0xB9, 0x05, 0x00, 0x31, 0xC0, 0x40, 0xE2, 0xFD, 0xCB]);

        Assert.Equal(5, cpu.GetRegister(Cpu8086.AX));
        Assert.Equal(0, cpu.GetRegister(Cpu8086.CX));
    }

    [Fact]
    public void SegmentOverrideReadsFromEs()
    {
        // mov ax,2000h; mov es,ax; mov al,es:[10h]; retf
        var cpu = Run(
            out _,
            [0xB8, 0x00, 0x20, 0x8E, 0xC0, 0x26, 0xA0, 0x10, 0x00, 0xCB],
            memory => memory.Write8(0x2000, 0x10, 0x5A));

        Assert.Equal(0x5A, cpu.GetRegister8(0));
    }

    [Fact]
    public void RepMovsbCopiesForwards()
    {
        // push cs; pop ds; mov si,40h; mov ax,2000h; mov es,ax; mov di,0; mov cx,4; cld; rep movsb; retf
        var code = new byte[0x44];
        new byte[]
        {
            0x0E, 0x1F, 0xBE, 0x40, 0x00, 0xB8, 0x00, 0x20, 0x8E, 0xC0, 0xBF, 0x00, 0x00, 0xB9, 0x04, 0x00, 0xFC,
            0xF3, 0xA4, 0xCB,
        }.CopyTo(code, 0);
        new byte[] { 1, 2, 3, 4 }.CopyTo(code, 0x40);
        RealModeMemory? memory = null;

        var cpu = Run(out var ports, code, loaded => memory = loaded);

        Assert.Equal([1, 2, 3, 4], Enumerable.Range(0, 4).Select(index => memory!.Read8(0x2000, (ushort)index)));
        Assert.Equal(0, cpu.GetRegister(Cpu8086.CX));
        Assert.Equal(4, cpu.GetRegister(Cpu8086.DI));
    }

    [Fact]
    public void OutAndInUseThePortBus()
    {
        // mov dx,388h; mov al,0BDh; out dx,al; inc dx; in al,dx; retf
        var cpu = Run(out var ports, [0xBA, 0x88, 0x03, 0xB0, 0xBD, 0xEE, 0x42, 0xEC, 0xCB]);

        Assert.Equal([(0x388, 0xBD)], ports.Writes);
        Assert.Equal([0x389], ports.Reads);
        Assert.Equal(0x77, cpu.GetRegister8(0));
    }

    [Fact]
    public void UnsupportedOpcodeFaultsInsteadOfRunning()
    {
        // nop; daa
        var fault = Assert.Throws<CpuFaultException>(() => Run(out _, [0x90, 0x27, 0xCB]));

        Assert.Equal(0x0001, fault.InstructionPointer);
    }

    [Fact]
    public void EndlessLoopExhaustsTheStepBudget()
    {
        // jmp $
        Assert.Throws<CpuFaultException>(() => Run(out _, [0xEB, 0xFE]));
    }

    [Fact]
    public void SoftwareInterruptRunsTheVectorAndIretReturnsWithTheFlags()
    {
        // Vector 1Ch -> 2000:0000: mov al,5; iret.  Main: stc; int 1Ch; retf.
        var cpu = Run(
            out _,
            [0xF9, 0xCD, 0x1C, 0xCB],
            memory =>
            {
                memory.Load(0x2000, [0xB0, 0x05, 0xCF]);
                memory.Write16(0, 0x1C * 4, 0x0000);
                memory.Write16(0, (0x1C * 4) + 2, 0x2000);
            });

        Assert.Equal(5, cpu.GetRegister8(0));
        Assert.True(cpu.CarryFlag);
    }

    [Fact]
    public void AnInterruptHookAnswersTheInterruptWithoutTheVectorTable()
    {
        // mov ah,0; int 1Ah; retf, with the hook returning 1234h in DX as the BIOS clock does.
        var memory = new RealModeMemory();
        memory.Load(CodeSegment, [0xB4, 0x00, 0xCD, 0x1A, 0xCB]);
        var cpu = new Cpu8086(memory, new RecordingPorts())
        {
            InterruptHook = (vector, machine) =>
            {
                if (vector != 0x1A)
                {
                    return false;
                }

                machine.SetRegister(Cpu8086.DX, 0x1234);
                return true;
            },
        };
        cpu.SetSegment(Cpu8086.SS, 0x0800);
        cpu.SetRegister(Cpu8086.SP, 0xFFFE);
        cpu.CallFar(CodeSegment, 0, 1_000);

        Assert.Equal(0x1234, cpu.GetRegister(Cpu8086.DX));
    }

    private static Cpu8086 Run(
        out RecordingPorts ports,
        byte[] code,
        Action<RealModeMemory>? prepare = null)
    {
        var memory = new RealModeMemory();
        memory.Load(CodeSegment, code);
        prepare?.Invoke(memory);
        ports = new RecordingPorts();
        var cpu = new Cpu8086(memory, ports);
        cpu.SetSegment(Cpu8086.SS, 0x0800);
        cpu.SetRegister(Cpu8086.SP, 0xFFFE);
        cpu.CallFar(CodeSegment, 0, 10_000);
        return cpu;
    }

    private sealed class RecordingPorts : IPortBus
    {
        public List<(int Port, int Value)> Writes { get; } = [];

        public List<int> Reads { get; } = [];

        public byte In(ushort port)
        {
            Reads.Add(port);
            return 0x77;
        }

        public void Out(ushort port, byte value) => Writes.Add((port, value));
    }
}
