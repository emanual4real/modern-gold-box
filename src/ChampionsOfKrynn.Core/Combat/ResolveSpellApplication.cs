using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record ResolveSpellApplication(
    CombatantState Target,
    bool Saved,
    bool AttackHit,
    int DamageApplied,
    bool EffectApplied,
    EffectId Effect,
    ushort Duration,
    byte Strength,
    IReadOnlyList<SpellPresentationEvent> PresentationEvents);
