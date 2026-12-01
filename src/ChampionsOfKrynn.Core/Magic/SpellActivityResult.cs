namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellActivityResult(bool Allowed, string? FailureReason = null);
