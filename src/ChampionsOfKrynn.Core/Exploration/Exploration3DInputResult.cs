namespace ChampionsOfKrynn.Core.Exploration;

public sealed record Exploration3DInputResult(
    bool Finished,
    Exploration3DInputAction? Action = null);
