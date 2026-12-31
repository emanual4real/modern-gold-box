namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclEvent(
    EclEventKind Kind,
    ushort? Value = null,
    ushort? DestinationAddress = null,
    int? MaximumLength = null,
    string? Text = null,
    IReadOnlyList<string>? Options = null,
    bool Clear = false,
    IReadOnlyList<ushort>? Values = null,
    // A question the port asks itself: the answer goes here instead of to script memory.
    Action<ushort>? Answered = null);
