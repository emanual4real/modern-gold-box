using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiEquipmentResult(
    Item? Weapon,
    Item? Shield,
    bool Changed,
    IReadOnlyList<EffectRemovalResult>? Removals = null);
