namespace ModernGoldBox.Formats;

/// <summary>
/// The first three fields of every JSON save and character file: what kind
/// of file it is, which layout version it uses, and which game wrote it.
/// </summary>
public sealed record SaveHeader(
    string Format,
    int Version,
    string Game);
