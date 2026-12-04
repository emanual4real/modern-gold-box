namespace ChampionsOfKrynn.Core.Combat;

public sealed record ResolveSpellResult(
    byte ElementMask,
    IReadOnlyList<ResolveSpellApplication> Applications);
