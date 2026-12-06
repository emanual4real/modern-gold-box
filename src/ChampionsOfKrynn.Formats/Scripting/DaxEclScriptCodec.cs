using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class DaxEclScriptCodec
{
    public const int MaximumDaxPayloadLength =
        EclScriptCodec.MaximumCodeLength + 2;

    private readonly DaxArchiveCodec archiveCodec = new();
    private readonly EclScriptCodec scriptCodec = new();

    public EclScript Read(ReadOnlySpan<byte> archiveData, byte scriptId)
    {
        var entry = archiveCodec.ReadEntry(
            archiveData,
            scriptId,
            MaximumDaxPayloadLength);
        return scriptCodec.Read(entry.Data);
    }
}
