using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

/// <summary>The three spell bytes (types.pas:38-39), each with its pending-scribe bit.</summary>
public sealed record RandomItemData(
    ScrollSpell First,
    ScrollSpell Second,
    ScrollSpell Third) : ItemVariant;
