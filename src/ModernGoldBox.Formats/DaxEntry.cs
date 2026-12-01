namespace ModernGoldBox.Formats;

public sealed record DaxEntry(
    byte Id,
    uint RelativePayloadOffset,
    int PayloadOffset,
    ushort DecodedSize,
    ushort StoredSize,
    byte[] Data);
