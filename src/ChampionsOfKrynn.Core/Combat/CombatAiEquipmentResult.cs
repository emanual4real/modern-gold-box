using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiEquipmentResult(
    Item? Weapon,
    Item? Shield,
    bool Changed);
