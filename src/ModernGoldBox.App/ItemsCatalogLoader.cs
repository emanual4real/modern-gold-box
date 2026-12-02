using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;

namespace ModernGoldBox.App;

public static class ItemsCatalogLoader
{
    public static BaseItemCatalog Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var length = stream.Length;
        if (length is not (BaseItemRecordCodec.ObservedFileLength or BaseItemRecordCodec.FileLength))
            throw new InvalidDataException($"ITEMS file has unsupported length {length}.");

        var bytes = new byte[checked((int)length)];
        stream.ReadExactly(bytes);
        if (stream.Length != length)
            throw new InvalidDataException("ITEMS file changed while it was read.");
        return BaseItemCatalogBuilder.Build(new BaseItemRecordCodec().ReadItemsFile(bytes));
    }
}
