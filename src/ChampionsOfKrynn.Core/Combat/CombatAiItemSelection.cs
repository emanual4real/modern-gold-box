using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiItemSelection(
    Item Item,
    SpellId Spell);
