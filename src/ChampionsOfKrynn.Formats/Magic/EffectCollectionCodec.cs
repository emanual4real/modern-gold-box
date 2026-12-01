using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Formats.Magic;

public sealed class EffectCollectionCodec
{
    private readonly EffectRecordCodec effectCodec = new();

    public IReadOnlyList<EffectRecordDto> Read(ReadOnlySpan<byte> data)
    {
        ItemCollectionCodec.EnsureWholeRecords(data.Length, EffectRecordCodec.SerializedLength, "TEffectRec", ".SFX");
        var records = new List<EffectRecordDto>(data.Length / EffectRecordCodec.SerializedLength);
        for (var offset = 0; offset < data.Length; offset += EffectRecordCodec.SerializedLength)
        {
            records.Add(effectCodec.Read(data.Slice(offset, EffectRecordCodec.SerializedLength)));
        }

        return records;
    }

    public byte[] Write(IReadOnlyList<EffectRecordDto> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var result = new byte[checked(records.Count * EffectRecordCodec.SerializedLength)];
        for (var index = 0; index < records.Count; index++)
        {
            effectCodec.Write(records[index]).CopyTo(result, index * EffectRecordCodec.SerializedLength);
        }

        return result;
    }
}
