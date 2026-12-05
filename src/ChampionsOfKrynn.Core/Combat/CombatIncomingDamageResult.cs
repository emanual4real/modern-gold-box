using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatIncomingDamageResult(
    CombatantState Target,
    int Damage,
    EffectId? PendingEffect);
