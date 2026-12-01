using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed record ScrollData(SpellId First, SpellId Second, SpellId Third) : ItemVariant;
