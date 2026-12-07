using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record PostCombatLoot(
    Money Money,
    IReadOnlyList<Item> Items);
