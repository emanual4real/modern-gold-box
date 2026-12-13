using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEncounterAction(
    int Round,
    CharacterId Actor,
    CombatAiDecision Decision,
    CombatAttackResult? Attack = null,
    CombatMoveResult? Movement = null,
    CombatRangedAttackResult? Ranged = null,
    CombatSpellEffectResult? Spell = null,
    CombatTurnResult? TurnUndead = null,
    CombatFleeResult? Flee = null,
    CombatSweepAttackResult? Sweep = null,
    bool CastDelayed = false,
    IReadOnlyList<CharacterId>? Taunted = null);
