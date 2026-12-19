namespace ModernGoldBox.Emulation.Cpu;

/// <summary>Raised when emulated code does something the interpreter does not support or that would trap on real
/// hardware: an unimplemented opcode, a divide error, HLT, a software interrupt, or running past its step budget.</summary>
public sealed class CpuFaultException(
    string message,
    ushort codeSegment,
    ushort instructionPointer) :
    Exception($"{message} at {codeSegment:X4}:{instructionPointer:X4}.")
{
    public ushort CodeSegment { get; } = codeSegment;

    public ushort InstructionPointer { get; } = instructionPointer;
}
