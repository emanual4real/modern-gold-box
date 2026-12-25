namespace ModernGoldBox.Core.Combat;

/// <summary>
/// What the source keeps for one creature during a fight: the <c>combat^</c> record, its arena location and the
/// <c>attacksLeft</c> pair of its character. One class for every game, under DKK's field names (types.pas, DKK, lines
/// 61-83). The character is reached only through <see cref="ICombatCharacter"/>.
/// </summary>
/// <remarks>
/// Renamed from CoK (<c>combatRec</c>): <c>turned</c> is <see cref="Panicked"/>, <c>flankCount</c> is
/// <see cref="AttacksTaken"/>, <c>curAtt</c> is <see cref="AttacksLeft1"/> and <see cref="AttacksLeft2"/>,
/// <c>castOk</c> is <see cref="CanCast"/>, <c>spellCast</c> is <see cref="SpellCast"/>.
/// Decided 2026-12-24 (shared-combat-plan.md, C0 Q1): fields only CoK has move in when the feature is shared, and
/// otherwise live in a per-game extension attached by the game.
/// </remarks>
public class CombatCreature(ICombatCharacter character)
{
    public ICombatCharacter Character { get; set; } = character;

    /// <summary>
    /// The side it fights on (CoK <c>hostile</c>, DKK <c>side</c>). Both Pascal sources keep it in the character record, so a
    /// game whose character holds it overrides this to read and write there; otherwise the creature stores it.
    /// </summary>
    public virtual CombatSide Side { get; set; }

    /// <summary>combat.spellCast: the queued spell as the shared spell number (<see cref="Magic.SpellKind"/>), 0 for none.</summary>
    public byte SpellCast { get; set; }

    /// <summary>combat.canCast: false while standing in a stinking cloud.</summary>
    public bool CanCast { get; set; }

    public bool CanUseItem { get; set; }

    /// <summary>combat.initiative, a ShortInt.</summary>
    public sbyte Initiative { get; set; }

    /// <summary>combat.attackForm: which attack count is in use.</summary>
    public byte AttackForm { get; set; }

    public byte Movement { get; set; }

    /// <summary>combat.attacked.</summary>
    public bool Attacked { get; set; }

    /// <summary>attacksLeft[1].</summary>
    public byte AttacksLeft1 { get; set; }

    /// <summary>attacksLeft[2].</summary>
    public byte AttacksLeft2 { get; set; }

    /// <summary>attacksLeft[form]; a form is 1 or 2.</summary>
    public byte AttacksLeft(int form) => form switch
    {
        1 => AttacksLeft1,
        2 => AttacksLeft2,
        _ => throw new ArgumentOutOfRangeException(nameof(form), "An attack form is 1 or 2."),
    };

    public void SetAttacksLeft(int form, byte attacks)
    {
        switch (form)
        {
            case 1:
                AttacksLeft1 = attacks;
                break;
            case 2:
                AttacksLeft2 = attacks;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(form), "An attack form is 1 or 2.");
        }
    }

    /// <summary>combat.dyingTurns: rounds spent dying; past 9 the creature dies.</summary>
    public byte DyingTurns { get; set; }

    /// <summary>combat.attacksTaken (CoK flankCount).</summary>
    public byte AttacksTaken { get; set; }

    /// <summary>combat.attackAngles.</summary>
    public byte AttackAngles { get; set; }

    public bool Guarding { get; set; }

    /// <summary>combat.aiStance: 1..4, or 5..6 one time in eight.</summary>
    public byte AiStance { get; set; }

    public bool Fleeing { get; set; }

    /// <summary>combat.panicked (CoK turned): forced to flee.</summary>
    public bool Panicked { get; set; }

    /// <summary>combat.turnAttempts: the times it has tried to turn undead.</summary>
    public byte TurnAttempts { get; set; }

    /// <summary>combat.sweepTargets: how many level-0 enemies a sweep may strike (decision CH-D2).</summary>
    public byte SweepTargets { get; set; }

    /// <summary>combat.target: the creature it is after.</summary>
    public CombatCreature? Target { get; set; }

    /// <summary>arenaLoc.x: the column of the upper-left cell of its icon.</summary>
    public int X { get; set; }

    /// <summary>arenaLoc.y: the row of the upper-left cell of its icon.</summary>
    public int Y { get; set; }

    /// <summary>arenaLoc.size: the icon's size; 0 when the creature is not in the arena.</summary>
    public byte IconSize { get; set; }

    /// <summary>combat.direction as a compass direction.</summary>
    public GridDirection Facing { get; set; }

    /// <summary>The creature stands in the arena (its icon size is not 0).</summary>
    public bool IsPlaced => IconSize != 0;
}
