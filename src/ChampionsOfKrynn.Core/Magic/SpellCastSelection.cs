namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellCastSelection(
    SpellId Spell,
    SpellCastSource Source);
