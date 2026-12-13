using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatDamageResult(
    int Applied,
    IReadOnlyList<EffectId> EffectsRemoved,
    SpellId? SpellInterrupted,
    bool BreathDamageCancelled = false,
    bool RingFireDamageCancelled = false)
{
    /// <summary>
    /// The damage after the defender's damage effects and before the
    /// hit-point cap: the source currentDamage passed to InflictDamage and
    /// printed by ProcessAttackResult.
    /// </summary>
    public int ModifiedDamage { get; init; }
}
