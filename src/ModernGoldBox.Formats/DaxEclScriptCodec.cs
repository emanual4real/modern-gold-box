namespace ModernGoldBox.Formats;

public sealed class DaxEclScriptCodec
{
    public const int MaximumDaxPayloadLength =
        EclScriptCodec.MaximumCodeLength + 2;

    private readonly DaxArchiveCodec archiveCodec = new();
    private readonly EclScriptCodec scriptCodec;

    public DaxEclScriptCodec(EclOpcodeLayout opcodes, ushort codeBase = EclScriptCodec.ZoneBase) =>
        scriptCodec = new(opcodes, codeBase);

    public EclScript Read(ReadOnlySpan<byte> archiveData, byte scriptId)
    {
        var entry = archiveCodec.ReadEntry(
            archiveData,
            scriptId,
            MaximumDaxPayloadLength);
        return scriptCodec.Read(entry.Data);
    }
}
