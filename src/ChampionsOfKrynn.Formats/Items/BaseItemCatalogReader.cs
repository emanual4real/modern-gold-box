using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class BaseItemCatalogReader
{
    private readonly BaseItemRecordCodec codec = new();

    public BaseItemCatalog Read(
        ReadOnlySpan<byte> data) =>
        BaseItemCatalogBuilder.Build(codec.ReadItemsFile(data));

    public ItemClassMaskCatalog ReadClassMasks(
        ReadOnlySpan<byte> data) =>
        BaseItemCatalogBuilder.BuildClassMasks(
            codec.ReadItemsFile(data));

    public BaseItemCatalog Read(string path)
    {
        var data = ReadFile(path);
        return Read(data);
    }

    public ItemClassMaskCatalog ReadClassMasks(string path)
    {
        var data = ReadFile(path);
        return ReadClassMasks(data);
    }

    private static byte[] ReadFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read);
        var length = stream.Length;
        if (length is not (
                BaseItemRecordCodec.ObservedFileLength or
                BaseItemRecordCodec.FileLength))
        {
            throw new InvalidDataException(
                $"ITEMS file has unsupported length {length}.");
        }

        var data = new byte[checked((int)length)];
        stream.ReadExactly(data);
        if (stream.Length != length)
        {
            throw new InvalidDataException(
                "ITEMS file changed while it was read.");
        }
        return data;
    }
}
