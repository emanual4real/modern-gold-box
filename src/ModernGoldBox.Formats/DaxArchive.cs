namespace ModernGoldBox.Formats;

public sealed record DaxArchive(
    IReadOnlyList<DaxEntry> Entries);
