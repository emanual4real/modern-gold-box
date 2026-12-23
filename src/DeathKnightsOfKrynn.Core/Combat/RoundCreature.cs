using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// What the source keeps for one creature during a fight: the <c>combat^</c> record (types.pas, DKK, lines 61-83)
/// and the <c>attacksLeft</c> pair of its character. A turn replaces <see cref="Character"/> when it changes the
/// character (status, hit points, effects).
/// </summary>
public sealed class RoundCreature(DeathKnightsCharacter character)
{
    public DeathKnightsCharacter Character { get; set; } = character;

    /// <summary>combat.spellCast.</summary>
    public byte SpellCast { get; set; }

    /// <summary>combat.canCast: 0 while standing in a stinking cloud.</summary>
    public bool CanCast { get; set; }

    public bool CanUseItem { get; set; }

    /// <summary>combat.initiative, a ShortInt.</summary>
    public sbyte Initiative { get; set; }

    /// <summary>combat.attackForm: which attack count is in use.</summary>
    public byte AttackForm { get; set; }

    public byte Movement { get; set; }

    /// <summary>combat.attacked.</summary>
    public bool Attacked { get; set; }

    /// <summary>character.attacksLeft[1].</summary>
    public byte AttacksLeft1 { get; set; }

    /// <summary>character.attacksLeft[2].</summary>
    public byte AttacksLeft2 { get; set; }

    /// <summary>combat.dyingTurns: rounds spent dying; past 9 the creature dies.</summary>
    public byte DyingTurns { get; set; }

    /// <summary>combat.attacksTaken.</summary>
    public byte AttacksTaken { get; set; }

    /// <summary>combat.attackAngles.</summary>
    public byte AttackAngles { get; set; }

    /// <summary>combat.guarding.</summary>
    public bool Guarding { get; set; }

    /// <summary>combat.aiStance: 1..4, or 5..6 one time in eight.</summary>
    public byte AiStance { get; set; }

    /// <summary>combat.fleeing.</summary>
    public bool Fleeing { get; set; }

    /// <summary>combat.panicked: forced to flee.</summary>
    public bool Panicked { get; set; }

    /// <summary>combat.turnAttempts: the times it has tried to turn undead.</summary>
    public byte TurnAttempts { get; set; }

    /// <summary>combat^.sweepTargets: how many level-0 enemies a sweep may strike (cbtacts.pas:SweepAttack).</summary>
    // DECIDED (user, 2026-12-23, Fix; CH-D2, copying CoK): nothing in DKK's cbtacts.pas, or any other unit, sets sweepTargets above 0 (cbtacts.pas:870
    // only clears it), so DKK characters never sweep. CoK sets the budget to the character's attack level at the start of each turn
    // (champions cbtacts.pas:227); the port does the same, from RoundStart.BeginRound.
    public byte SweepTargets { get; set; }

    /// <summary>combat.target: the creature it is after.</summary>
    public RoundCreature? Target { get; set; }

    /// <summary>arenaLoc.x: the column of the upper-left cell of its icon.</summary>
    public int X { get; set; }

    /// <summary>arenaLoc.y: the row of the upper-left cell of its icon.</summary>
    public int Y { get; set; }

    /// <summary>arenaLoc.size: the icon's size; 0 when the creature is not in the arena (placed nowhere, or put out of play).</summary>
    public byte IconSize { get; set; }

    /// <summary>combat.direction as a compass direction.</summary>
    public ModernGoldBox.Core.GridDirection Facing { get; set; }
}
