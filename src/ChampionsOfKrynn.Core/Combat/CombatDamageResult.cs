using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatDamageResult(
    int Applied,
    IReadOnlyList<EffectId> EffectsRemoved,
    SpellId? SpellInterrupted,
    bool BreathDamageCancelled = false,
    bool RingFireDamageCancelled = false);
