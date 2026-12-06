using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed record RandomItemData(
    SpellId First,
    SpellId Second,
    SpellId Third) : ItemVariant;
