using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatMoveAttack(
    CombatMoveKind Kind,
    CharacterId Attacker,
    CombatAttackResult Result);
