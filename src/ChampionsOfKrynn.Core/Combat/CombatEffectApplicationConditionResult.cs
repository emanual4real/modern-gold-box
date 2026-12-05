using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEffectApplicationConditionResult(
    CombatantState Target,
    EffectId? PendingEffect);
