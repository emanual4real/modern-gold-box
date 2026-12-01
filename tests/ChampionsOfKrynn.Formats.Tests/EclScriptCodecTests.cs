using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclScriptCodecTests
{
    [Fact]
    public void ReadsFiveEntryPointsAndDecodesInstruction()
    {
        var payload = CreateScript();
        var codec = new EclScriptCodec();

        var script = codec.Read(payload);
        var instruction = codec.Decode(script, 0x8014);

        Assert.Equal(20, script.HeaderLength);
        Assert.Equal(new ushort[] { 0x8014, 0x8014, 0x8014, 0x8014, 0x8014 }, script.EntryPoints);
        Assert.Equal(0x03, instruction.Opcode);
        Assert.Equal(2, instruction.Operands.Count);
        Assert.Equal(EclOperandKind.ByteLiteral, instruction.Operands[0].Kind);
        Assert.Equal(4, instruction.Operands[0].Value);
    }

    [Fact]
    public void RejectsTruncatedPayload()
    {
        Assert.Throws<EndOfStreamException>(
            () => new EclScriptCodec().Read([1]));
    }

    [Fact]
    public void RejectsEntryPointOutsideCode()
    {
        var payload = CreateScript();
        payload[4] = 0xFF;
        payload[5] = 0xFF;

        var error = Assert.Throws<InvalidDataException>(
            () => new EclScriptCodec().Read(payload));

        Assert.Contains("outside", error.Message);
    }

    [Fact]
    public void RejectsVariableStringOperandExplicitly()
    {
        var payload = CreateScript();
        payload[22] = 1;
        payload[23] = 0x80;
        payload[24] = 1;

        var script = new EclScriptCodec().Read(payload);

        Assert.Throws<InvalidDataException>(
            () => new EclScriptCodec().Decode(script, 0x8014));
    }

    [Fact]
    public void SessionStartsAtInitialEntryAndStepsByInstructionLength()
    {
        var script = new EclScriptCodec().Read(CreateScript());
        var session = new EclSession(script);

        var instruction = session.Step();

        Assert.Equal(0x8014, instruction.Address);
        Assert.Equal(instruction.Address + instruction.Length, session.State.InstructionPointer);
        Assert.Equal(0x03, session.Memory.ReadByte(0x8014));
    }

    private static byte[] CreateScript()
    {
        var data = new byte[36];
        for (var index = 0; index < 5; index++)
        {
            var offset = 2 + index * 4;
            data[offset] = 0;
            data[offset + 1] = 2;
            data[offset + 2] = 0x14;
            data[offset + 3] = 0x80;
        }

        data[22] = 0x03;
        data[23] = 0;
        data[24] = 4;
        data[25] = 0;
        data[26] = 0;
        data[27] = 5;
        return data;
    }
}
