using ModernGoldBox.Formats;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolOfRadianceEclTests
{
    private readonly EclScriptCodec codec = new(PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.CodeBase);

    [Fact]
    public void ReadsTheFiveEntriesAtTheScriptBase()
    {
        // OVL07.PAS:134-165: five one-operand reads of four bytes each, then the code at $9914.
        var script = codec.Read(Payload(0x00));

        Assert.Equal([0x9914, 0x9914, 0x9914, 0x9914, 0x9914], script.EntryPoints);
        Assert.Equal((byte)0, codec.Decode(script, 0x9914).Opcode);
    }

    // The handlers' DecodeOperands counts, OVL03.PAS:422 (12), 1956 (54), 1507 (41).
    [Theory]
    [InlineData(12, 3)]
    [InlineData(54, 2)]
    [InlineData(41, 14)]
    [InlineData(36, 0)]
    public void DecodesAsManyOperandsAsTheHandler(byte opcode, int operands)
    {
        var code = new List<byte> { opcode };
        for (var index = 0; index < operands; index++)
        {
            code.AddRange([0x00, (byte)index]);
        }

        var instruction = codec.Decode(codec.Read(Payload([.. code])), 0x9914);

        Assert.Equal(operands, instruction.Operands.Count);
        Assert.Equal(code.Count, instruction.Length);
    }

    [Fact]
    public void AComputedJumpListsAsManyTargetsAsItsSecondOperand()
    {
        // OVL03.PAS:1266-1270: the choice, the count, then the addresses.
        var script = codec.Read(Payload(37, 0x00, 1, 0x00, 2, 0x01, 0x14, 0x99, 0x01, 0x14, 0x99));

        Assert.Equal(4, codec.Decode(script, 0x9914).Operands.Count);
    }

    // The two-byte DAX prefix, five entry operands pointing at the first command, then the code.
    private static byte[] Payload(params byte[] code) =>
        [0x88, 0x13, .. Enumerable.Repeat(new byte[] { 0, 0x01, 0x14, 0x99 }, 5).SelectMany(entry => entry), .. code];
}
