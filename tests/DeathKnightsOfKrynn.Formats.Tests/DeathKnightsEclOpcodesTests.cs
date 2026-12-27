using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class DeathKnightsEclOpcodesTests
{
    [Fact]
    public void SkipTableDiffersFromTheCommandsOnlyWhereTheSourceDoes()
    {
        var different = Enumerable.Range(0, 0x42)
            .Select(opcode => (byte)opcode)
            .Where(opcode =>
                DeathKnightsEclOpcodes.Layout[opcode] != DeathKnightsEclOpcodes.SkipLayout[opcode]);

        Assert.Equal([0x0C, 0x15, 0x25, 0x26, 0x27, 0x2B, 0x31, 0x34, 0x36], different);
    }

    // eclvm.pas:1029-1045: four operands, the last counting the item ids.
    [Fact]
    public void TreasureReadsAsManyItemsAsItsFourthOperand()
    {
        var instruction = Decode([0x27, 0, 1, 0, 2, 0, 3, 0, 2, 0, 40, 0, 41, 0x00]);

        Assert.Equal(6, instruction.Operands.Count);
        Assert.Equal(13, instruction.Length);
    }

    // eclvm.pas:362-381: SETUP MONSTER loads four.
    [Fact]
    public void SetupMonsterReadsFourOperands() =>
        Assert.Equal(9, Decode([0x0C, 0, 1, 0, 2, 0, 3, 0, 4]).Length);

    private static EclInstruction Decode(byte[] code) =>
        new EclScriptCodec(DeathKnightsEclOpcodes.Layout)
            .Decode(new([], code, 0), EclScriptCodec.ZoneBase);
}
