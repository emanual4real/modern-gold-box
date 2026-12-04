namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellSelectionResult(
    SpellSelectionKey Key,
    int Index,
    SpellId? Spell,
    SpellMenuEntry? Entry = null)
{
    public bool Canceled =>
        Key is SpellSelectionKey.None or SpellSelectionKey.Exit;
}
