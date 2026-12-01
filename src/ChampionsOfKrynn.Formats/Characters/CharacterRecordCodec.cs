namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterRecordCodec
{
    public const int SerializedLength = 409;

    public CharacterRecordDto Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < SerializedLength)
        {
            throw new EndOfStreamException(
                $"A TCharRecord requires {SerializedLength} bytes; only {data.Length} bytes are available.");
        }

        _ = PascalString15.Parse(data[..PascalString15.SerializedLength]);
        return new(data[..SerializedLength].ToArray());
    }

    public byte[] Write(CharacterRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return record.CopyRawData();
    }
}
