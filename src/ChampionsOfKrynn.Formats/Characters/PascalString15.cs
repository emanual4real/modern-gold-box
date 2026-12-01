using System.Text;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed record PascalString15
{
    private readonly byte[] payload;

    private PascalString15(byte[] payload, string value)
    {
        this.payload = payload;
        Value = value;
    }

    public const int MaximumLength = 15;
    public const int SerializedLength = MaximumLength + 1;

    public string Value { get; }
    public ReadOnlyMemory<byte> RawPayload => payload;

    public static PascalString15 Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < SerializedLength)
        {
            throw new EndOfStreamException($"A Pascal String[15] requires {SerializedLength} bytes.");
        }

        var length = data[0];
        if (length > MaximumLength)
        {
            throw new FormatException($"Pascal string length {length} exceeds {MaximumLength}.");
        }

        var payload = data[1..SerializedLength].ToArray();
        return new(payload, Encoding.Latin1.GetString(payload, 0, length));
    }

    public static PascalString15 Create(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var encoded = Encoding.Latin1.GetBytes(value);
        if (encoded.Length > MaximumLength)
        {
            throw new ArgumentException($"A Pascal String[15] cannot exceed {MaximumLength} bytes.", nameof(value));
        }

        var payload = new byte[MaximumLength];
        encoded.CopyTo(payload, 0);
        return new(payload, value);
    }

    public void WriteTo(Span<byte> destination)
    {
        if (destination.Length < SerializedLength)
        {
            throw new EndOfStreamException($"A Pascal String[15] requires {SerializedLength} bytes.");
        }

        destination[0] = checked((byte)Encoding.Latin1.GetByteCount(Value));
        payload.CopyTo(destination[1..SerializedLength]);
    }
}
