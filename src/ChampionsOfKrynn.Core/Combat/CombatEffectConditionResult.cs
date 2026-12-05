using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEffectConditionResult(
    byte Condition,
    CharacterId Character,
    IReadOnlyList<EffectId> Encountered,
    IReadOnlyList<EffectId> Applied,
    IReadOnlyList<EffectId> Unsupported,
    ItemId? DisarmedItemId = null);
