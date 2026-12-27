using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The operands of Death Knights of Krynn's script commands: what each command
/// reads when it runs, and what a false IF steps over, which differs for some.
/// </summary>
public static class DeathKnightsEclOpcodes
{
    /// <summary>The LoadEclVars calls of each command (eclvm.pas, DispatchEclCommand, lines 1622-1680).</summary>
    public static readonly EclOpcodeLayout Layout = new(Table());

    /// <summary>
    /// The operands a false IF steps over (SkipEclCmd, eclmenu.pas:884-898);
    /// for any other opcode it steps over the opcode byte alone.
    /// </summary>
    // SOURCE DEFECT: eclmenu.pas:888-894 steps over fewer operands than
    // these commands read: 3 of the 4 of SETUP MONSTER ($0C; eclvm.pas:362-381),
    // 1 of the 2 of CLOCK ($34; 1248-1257) and ADD NPC ($36; 1300-1316), and
    // only the opcode byte of VERTICAL MENU ($15), ON GOTO ($25), ON GOSUB
    // ($26), TREASURE ($27) and the HORIZONTAL MENUs ($2B, $31). A false IF
    // before one of them goes on inside its operands. Kept as the source does it.
    public static readonly EclOpcodeLayout SkipLayout = new(SkipTable());

    private static Dictionary<byte, EclOperandLayout> Table()
    {
        var table = new Dictionary<byte, EclOperandLayout>();
        Add(table, 1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1F, 0x20, 0x2C, 0x2D, 0x32, 0x38, 0x39, 0x3C, 0x3F, 0x40);
        Add(table, 2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x34, 0x36, 0x41);
        Add(table, 3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Add(table, 4, 0x0C, 0x14);
        Add(table, 5, 0x2E);
        Add(table, 6, 0x1E);
        table.Add(0x15, new(3, HasList: true));
        table.Add(0x25, new(2, HasList: true));
        table.Add(0x26, new(2, HasList: true));
        table.Add(0x27, new(4, HasList: true));
        table.Add(0x2B, new(2, HasList: true));
        table.Add(0x31, new(2, HasList: true));
        return table;
    }

    private static Dictionary<byte, EclOperandLayout> SkipTable()
    {
        var table = new Dictionary<byte, EclOperandLayout>();
        Add(table, 1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1F, 0x20, 0x2C, 0x2D, 0x32, 0x34, 0x36, 0x38, 0x39, 0x3C,
            0x3F, 0x40);
        Add(table, 2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x41);
        Add(table, 3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x0C, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Add(table, 4, 0x14);
        Add(table, 5, 0x2E);
        Add(table, 6, 0x1E);
        return table;
    }

    private static void Add(Dictionary<byte, EclOperandLayout> table, int operands, params byte[] opcodes)
    {
        foreach (var opcode in opcodes)
        {
            table.Add(opcode, new(operands));
        }
    }
}
