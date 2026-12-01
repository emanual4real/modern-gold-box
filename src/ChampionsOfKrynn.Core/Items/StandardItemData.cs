using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed record StandardItemData(byte Charges, EffectId Effect, byte Special) : ItemVariant;
