using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// What the source keeps for one creature during a fight: the <c>combat^</c> record (types.pas, DKK, lines 61-83)
/// and the <c>attacksLeft</c> pair of its character. The fields live in the shared <see cref="CombatCreature"/>
/// (shared-combat-plan.md, C0 Q1); this type adds DKK's character, which a turn replaces when it changes the
/// character (status, hit points, effects).
/// </summary>
// DECIDED (user, 2026-12-23, Fix; CH-D2, copying CoK): nothing in DKK's cbtacts.pas, or any other unit, sets sweepTargets above 0
// (cbtacts.pas:870 only clears it), so DKK characters never sweep. CoK sets the budget to the character's attack level at the
// start of each turn (champions cbtacts.pas:227); the port does the same, from CombatRoundStart.BeginRound (CombatCreature.SweepTargets).
public sealed class RoundCreature(DeathKnightsCharacter character) : CombatCreature(character), IEffectSubject
{
    public new DeathKnightsCharacter Character
    {
        get => (DeathKnightsCharacter)base.Character;
        set => base.Character = value;
    }

    /// <summary>combat.side: DKK keeps it in the character record (<c>Combat.Side</c>).</summary>
    public override CombatSide Side
    {
        get => (CombatSide)Character.Combat.Side;
        set => Character.Combat.Side = (sbyte)value;
    }

    /// <summary>combat.target: the creature it is after.</summary>
    public new RoundCreature? Target
    {
        get => (RoundCreature?)base.Target;
        set => base.Target = value;
    }

    private const byte AnimatedPlayer = 0xB3;

    IReadOnlyList<Effect> IEffectSubject.Effects
    {
        get => Character.Effects;
        set => Character.Effects = value;
    }

    byte IEffectSubject.SpellResistance => Character.Combat.SpellResistance;

    CreatureStatus IEffectSubject.Status
    {
        get => Character.Status;
        set => Character.Status = value;
    }

    bool IEffectSubject.InPlay
    {
        get => Character.Enabled;
        set => Character.Enabled = value;
    }

    byte IEffectSubject.HitPoints
    {
        get => Character.HitPoints.Current;
        set => Character.HitPoints.Current = value;
    }

    byte IEffectSubject.MaximumHitPoints => Character.HitPoints.Maximum;

    bool IEffectSubject.OnlyGoesDown => (Character.Identity.ImmunityFlags & 0x08) != 0;

    bool IEffectSubject.IsAnimatedMember => Character.Identity.Npc == AnimatedPlayer;
}
