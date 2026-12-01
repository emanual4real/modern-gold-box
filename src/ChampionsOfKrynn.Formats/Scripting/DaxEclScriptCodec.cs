using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class DaxEclScriptCodec
{
    private readonly DaxArchiveCodec archiveCodec = new();
    private readonly EclScriptCodec scriptCodec = new();

    public EclScript Read(ReadOnlySpan<byte> archiveData, byte scriptId)
    {
        var archive = archiveCodec.Read(archiveData);
        var entry = archiveCodec.GetEntry(archive, scriptId);
        return scriptCodec.Read(entry.Data);
    }
}
