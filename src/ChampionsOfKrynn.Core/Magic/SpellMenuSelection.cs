namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellMenuSelection(
    IReadOnlyList<SpellId> Spells,
    IReadOnlyList<byte> LevelBreaks,
    IReadOnlyList<SpellMenuEntry>? Entries = null);
