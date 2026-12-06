namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclRunState
{
    private readonly Stack<ushort> returns = [];

    public EclRunState(ushort instructionPointer)
    {
        SetInstructionPointer(instructionPointer);
    }

    public ushort InstructionPointer { get; private set; }
    public int ReturnDepth => returns.Count;
    public bool Stopped { get; private set; }
    public bool PartyDefeated { get; private set; }

    public void SetInstructionPointer(ushort address)
    {
        if (address < GbvmMemory.Zone3Base || address > GbvmMemory.Zone3Top)
        {
            throw new ArgumentOutOfRangeException(
                nameof(address),
                address,
                "ECL instruction addresses must remain inside Zone 3.");
        }

        InstructionPointer = address;
        Stopped = false;
    }

    public void PushReturn(ushort address)
    {
        SetInstructionPointerBounds(address);
        returns.Push(address);
    }

    public ushort PopReturn()
    {
        if (!returns.TryPop(out var address))
        {
            throw new InvalidOperationException("The ECL return stack is empty.");
        }

        InstructionPointer = address;
        return address;
    }

    public void Stop() => Stopped = true;
    public void DefeatParty()
    {
        PartyDefeated = true;
        Stop();
    }
    public void ClearReturnStack() => returns.Clear();

    private static void SetInstructionPointerBounds(ushort address)
    {
        if (address < GbvmMemory.Zone3Base || address > GbvmMemory.Zone3Top)
        {
            throw new ArgumentOutOfRangeException(nameof(address));
        }
    }
}
