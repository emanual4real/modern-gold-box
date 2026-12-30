using ModernGoldBox.Formats;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>The operands and addresses of Pool of Radiance's script commands (ovl03, ovl07).</summary>
public static class PoolOfRadianceEcl
{
    /// <summary>OVL07.PAS:148, InitScript: the loaded script starts at $9900.</summary>
    public const ushort CodeBase = 0x9900;

    /// <summary>The operand counts each handler in OVL03.PAS decodes. A command not listed has none.</summary>
    // SOURCE DEFECT: OVL07.PAS:1037-1038, SkipCommand, decodes 2 operands for command 12 where ShowEncounterCommand
    // (OVL03.PAS:422) decodes 3, and 1 for command 54 where AddComputerMemberCommand (OVL03.PAS:1956) decodes 2, so a
    // condition that skips either one leaves the script position inside it. The layout holds the handlers' counts.
    public static readonly EclOpcodeLayout Layout = new(Table());

    /// <summary>The operands OVL07.PAS:SkipCommand (1033-1057) reads past; a command not listed is skipped as one byte.</summary>
    // SOURCE DEFECT: OVL07.PAS:1037-1038 decodes 2 operands for command 12 (it takes 3) and 1 for command 54 (2), and none
    // for the list commands 21, 37, 38 and 43, so the script goes on inside a skipped one. No production script puts a
    // condition before any of them on a path from its entry points (checked 2026-12-28).
    public static readonly EclOpcodeLayout SkipLayout = new(SkipTable());

    public static DaxEclScriptCodec DaxCodec() => new(Layout, CodeBase);

    private static Dictionary<byte, EclOperandLayout> SkipTable()
    {
        var table = new Dictionary<byte, EclOperandLayout>();
        void Add(int operands, params byte[] opcodes)
        {
            foreach (var opcode in opcodes)
            {
                table.Add(opcode, new(operands));
            }
        }

        Add(1, 1, 2, 10, 14, 17, 18, 29, 32, 45, 50, 52, 54, 56, 57, 60);
        Add(2, 3, 8, 9, 12, 15, 16, 31, 34);
        Add(3, 4, 5, 6, 7, 11, 33, 40, 42, 47, 48, 53, 55, 59);
        Add(4, 20, 35);
        Add(5, 46);
        Add(6, 30, 44);
        Add(8, 39);
        Add(14, 41);
        return table;
    }

    private static Dictionary<byte, EclOperandLayout> Table()
    {
        var table = new Dictionary<byte, EclOperandLayout>();
        void Add(int operands, params byte[] opcodes)
        {
            foreach (var opcode in opcodes)
            {
                table.Add(opcode, new(operands));
            }
        }

        Add(1, 1, 2, 10, 14, 17, 18, 29, 32, 45, 50, 52, 56, 57, 60);
        Add(2, 3, 8, 9, 15, 16, 34, 54);
        Add(3, 4, 5, 6, 7, 11, 12, 33, 40, 42, 47, 48, 53, 55, 59);
        Add(4, 20, 35);
        Add(5, 46);
        Add(6, 30, 44);
        Add(8, 39);
        Add(14, 41);
        // The list menu (OVL03.PAS:872-877), the two computed jumps (1266-1270) and the prompt menu (923-927).
        table.Add(21, new(3, HasList: true));
        table.Add(37, new(2, HasList: true));
        table.Add(38, new(2, HasList: true));
        table.Add(43, new(2, HasList: true));
        return table;
    }
}
