namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>The operands of Champions of Krynn's script commands.</summary>
public static class KrynnEclOpcodes
{
    public static readonly EclOpcodeLayout Layout = new(Table());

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

        // PROTECTION ($3C) is absent: eclvm.pas:EclProtection (lines
        // 1828-1831) reads no operands.
        Add(1, 0x01, 0x02, 0x0A, 0x0E, 0x11, 0x12, 0x1D, 0x20, 0x2D, 0x32, 0x38, 0x39, 0x3F, 0x40);
        Add(2, 0x03, 0x08, 0x09, 0x0F, 0x10, 0x1F, 0x22, 0x34, 0x36, 0x41);
        Add(3, 0x04, 0x05, 0x06, 0x07, 0x0B, 0x0C, 0x21, 0x28, 0x2A, 0x2F, 0x30, 0x35, 0x37, 0x3B);
        Add(4, 0x14, 0x23);
        Add(5, 0x2E);
        Add(6, 0x1E, 0x2C);
        Add(8, 0x27);
        Add(14, 0x29);
        // ON GOTO and ON GOSUB list their targets; the menus their options.
        table.Add(0x25, new(2, HasList: true));
        table.Add(0x26, new(2, HasList: true));
        table.Add(0x15, new(3, HasList: true, ListRequired: true));
        table.Add(0x2B, new(2, HasList: true, ListRequired: true));
        return table;
    }
}
