using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>The five places a script is entered at, in the order of its header (OVL07.PAS:InitScript, 156-166).</summary>
public enum PoolScriptEntry
{
    Step,
    Search,
    BeforeCamp,
    CampInterrupted,
    Initial,
}

/// <summary>Runs Pool of Radiance's scripts (OVL03.PAS). A command not handled yet stops with an error.</summary>
// Unimplemented: every command but those of ScriptInterpreter (OVL03.PAS:DispatchCommand, 2166).
public sealed class PoolScriptMachine : ScriptInterpreter
{
    private readonly EclScriptCodec header = new(PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.CodeBase);

    public PoolScriptMachine(IRandom random)
        : this(random, new PoolScriptMemory())
    {
    }

    private PoolScriptMachine(IRandom random, PoolScriptMemory memory)
        : base(memory, PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.SkipLayout, random, PoolOfRadianceEcl.CodeBase) =>
        Memory = memory;

    public PoolScriptMemory Memory { get; }

    /// <summary>Loads a script block and resets the machine (OVL07.PAS:LoadEcl and InitScript, 134-200).</summary>
    /// <param name="block">A block of an ECL archive, its two-byte prefix included.</param>
    /// <param name="keepVariables">A loaded game keeps the script's own variables (SkipAreaScriptLoad).</param>
    public void Load(byte[] block, bool keepVariables = false)
    {
        ArgumentNullException.ThrowIfNull(block);
        var parsed = header.Read(block);
        Memory.LoadCode(block.AsSpan(2));
        Begin(new(parsed.EntryPoints, Memory.Code, parsed.HeaderLength));
        // Spells are allowed again, the 3D view is shown, and the words the engine marks are reset.
        Memory[0x49E5] = 0;
        Memory[0x49E6] = 1;
        Memory[0x6DE1] = 0xFF;
        Memory[0x6DD2] = 0;
        Memory[0x6DD3] = 0;
        if (keepVariables)
        {
            return;
        }
        for (ushort address = 0x4A00; address < 0x4A20; address++)
        {
            Memory[address] = 0;
        }
        for (ushort address = 0x6E79; address <= 0x6E82; address++)
        {
            Memory[address] = 0;
        }
    }

    /// <summary>Runs from an entry point until the script ends (OVL03.PAS:RunScriptFrom, 2225).</summary>
    public void Run(PoolScriptEntry entry)
    {
        Next = EntryPoint((int)entry);
        Stopped = false;
        // Scripts loop on their menus, which will pause the run; nothing does yet, so a run is bounded.
        for (var commands = 0; !Stopped; commands++)
        {
            if (commands > 100_000)
            {
                throw new InvalidOperationException($"A script runs without end at 0x{Next:X4}.");
            }
            var instruction = Fetch();
            LoadOperandStrings(instruction);
            if (!TryExecuteShared(instruction))
            {
                throw new NotSupportedException(
                    $"Script command {instruction.Opcode} at 0x{instruction.Address:X4} is not implemented.");
            }
        }
    }

    // OVL03.PAS:ReturnCommand (657-670): with no call to go back to, the script goes on after the command.
    protected override void ReturnWithoutCall()
    {
    }

    // OVL03.PAS:CompareBothPairsCommand (673-690) compares four numbers, never strings.
    protected override bool BothPairsMatch(IReadOnlyList<EclOperand> operands)
    {
        ArgumentNullException.ThrowIfNull(operands);
        return Value(operands[0]) == Value(operands[1]) && Value(operands[2]) == Value(operands[3]);
    }
}
