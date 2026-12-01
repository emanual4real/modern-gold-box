using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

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
    public void AcceptsWordAddressShapedEntryOperandsWithoutDereferencing()
    {
        var payload = CreateScript();
        for (var index = 0; index < 5; index++)
        {
            payload[3 + index * 4] = 1;
        }

        var script = new EclScriptCodec().Read(payload);

        Assert.Equal(0x8014, script.EntryPoints[0]);
        Assert.Equal(0x8014, script.EntryPoints[4]);
    }

    [Fact]
    public void DecodesVariableStringOperand()
    {
        var payload = CreateScript();
        payload[22] = 1;
        payload[23] = 0x80;
        payload[24] = 1;

        var script = new EclScriptCodec().Read(payload);

        var instruction = new EclScriptCodec().Decode(script, 0x8014);

        Assert.Equal(EclOperandKind.InlineString, instruction.Operands[0].Kind);
        Assert.Equal(string.Empty, instruction.Operands[0].Text);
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

    [Fact]
    public void SessionCanStartAtNamedSearchEntry()
    {
        var script = new EclScript(
            [0x8010, 0x8020, 0x8030, 0x8040, 0x8050],
            new byte[0x100],
            20);

        var session = new EclSession(
            script,
            EclEntryPoint.SearchLocation);

        Assert.Equal(0x8050, session.State.InstructionPointer);
    }

    [Fact]
    public void DecodesComputedJumpListUsingResolvedCount()
    {
        var payload = CreateScript();
        payload = payload[..34];
        payload[22] = 0x25;
        payload[23] = 0;
        payload[24] = 1;
        payload[25] = 1;
        payload[26] = 0;
        payload[27] = 0x4B;
        payload[28] = 2;
        payload[29] = 0x20;
        payload[30] = 0x80;
        payload[31] = 2;
        payload[32] = 0x24;
        payload[33] = 0x80;
        var script = new EclScriptCodec().Read(payload);

        var instruction = new EclScriptCodec().Decode(
            script,
            0x8014,
            _ => 2);

        Assert.Equal(4, instruction.Operands.Count);
        Assert.Equal(12, instruction.Length);
        Assert.Equal(0x8024, instruction.Operands[3].Value);
    }

    [Fact]
    public void RejectsTruncatedComputedJumpList()
    {
        var payload = CreateScript()[..29];
        payload[22] = 0x25;
        payload[23] = 0;
        payload[24] = 0;
        payload[25] = 0;
        payload[26] = 2;
        payload[27] = 2;
        payload[28] = 0x20;
        var script = new EclScriptCodec().Read(payload);

        Assert.Throws<EndOfStreamException>(
            () => new EclScriptCodec().Decode(script, 0x8014));
    }

    [Fact]
    public void DecodesPackedInlineString()
    {
        var payload = CreateScript();
        var packed = PackGameCharacters("TEST");
        var data = new byte[36];
        payload.CopyTo(data, 0);
        data[22] = 0x11;
        data[23] = 0x80;
        data[24] = (byte)packed.Length;
        packed.CopyTo(data, 25);
        var script = new EclScriptCodec().Read(data);

        var instruction = new EclScriptCodec().Decode(script, 0x8014);

        Assert.Equal("TEST", instruction.Operands[0].Text);
        Assert.Equal(6, instruction.Length);
    }

    [Fact]
    public void DecodesVariableHorizontalMenuOperands()
    {
        var first = PackGameCharacters("YES");
        var second = PackGameCharacters("NO");
        var payload = CreateScript();
        var data = new byte[40];
        payload.CopyTo(data, 0);
        var position = 22;
        data[position++] = 0x2B;
        data[position++] = 2;
        data[position++] = 0x00;
        data[position++] = 0x4B;
        data[position++] = 0;
        data[position++] = 2;
        data[position++] = 0x80;
        data[position++] = (byte)first.Length;
        first.CopyTo(data, position);
        position += first.Length;
        data[position++] = 0x80;
        data[position++] = (byte)second.Length;
        second.CopyTo(data, position);
        var script = new EclScriptCodec().Read(data);

        var instruction = new EclScriptCodec().Decode(script, 0x8014);

        Assert.Equal(4, instruction.Operands.Count);
        Assert.Equal("YES", instruction.Operands[2].Text);
        Assert.Equal("NO", instruction.Operands[3].Text);
    }

    [Fact]
    public void ReadsEclPayloadFromDaxEntry()
    {
        var scriptPayload = CreateScript();
        var stored = new byte[scriptPayload.Length + 1];
        stored[0] = (byte)(scriptPayload.Length - 1);
        scriptPayload.CopyTo(stored, 1);
        var archive = CreateDaxArchive(
            57,
            checked((ushort)scriptPayload.Length),
            stored);

        var script = new DaxEclScriptCodec().Read(archive, 57);

        Assert.Equal(0x8014, script.EntryPoints[0]);
        Assert.Equal(EclScriptCodec.ZoneBase + 20, script.EntryPoints[4]);
    }

    private static byte[] PackGameCharacters(string text)
    {
        var values = text.Select(character =>
            character is >= 'A' and <= '_' ? character - 'A' + 1 : (int)character)
            .ToArray();
        var length = (values.Length * 6 + 7) / 8;
        var bytes = new byte[length];
        var bit = 0;
        foreach (var value in values)
        {
            for (var source = 5; source >= 0; source--)
            {
                if ((value & (1 << source)) != 0)
                {
                    bytes[bit / 8] |= (byte)(1 << (7 - bit % 8));
                }

                bit++;
            }
        }

        return bytes;
    }

    private static byte[] CreateDaxArchive(
        byte id,
        ushort decodedSize,
        byte[] stored)
    {
        var data = new byte[11 + stored.Length];
        Span<byte> bytes = data;
        var writer = new LittleEndianWriter(bytes);
        writer.WriteUInt16(DaxArchiveCodec.EntrySize);
        writer.WriteByte(id);
        writer.WriteUInt32(0);
        writer.WriteUInt16(decodedSize);
        writer.WriteUInt16((ushort)stored.Length);
        stored.CopyTo(data, 11);
        return data;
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
