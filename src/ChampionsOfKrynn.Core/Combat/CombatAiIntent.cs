namespace ChampionsOfKrynn.Core.Combat;

public enum CombatAiIntent : byte
{
    Done = 0,
    Flee = 1,
    Surrender = 2,
    TurnUndead = 3,
    MeleeAttack = 4,
    RangedAttack = 5,
    CastSpell = 6,
    Move = 7,
    Guard = 8,
    UseItem = 9,
    Yell = 10,
}
