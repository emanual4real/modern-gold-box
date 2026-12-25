using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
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
public sealed class RoundCreature(DeathKnightsCharacter character) : CombatCreature(character), IKrynnEffectSubject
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

    Race IKrynnEffectSubject.Race => Character.Identity.Race;

    void IKrynnEffectSubject.ForgetPendingSpells()
    {
        if (Character.Spells is { } block)
        {
            Character.Spells = block.With(edit => edit.Memorized = [.. block.Memorized.Where(entry => !entry.Pending)]);
        }
    }

    int IKrynnEffectSubject.Alignment => Character.Identity.Alignment;

    byte IKrynnEffectSubject.TypeFlags => Character.Identity.TypeFlags;

    byte IKrynnEffectSubject.ImmunityFlags => Character.Identity.ImmunityFlags;

    byte IKrynnEffectSubject.Npc
    {
        get => Character.Identity.Npc;
        set => Character.Identity.Npc = value;
    }

    bool IKrynnEffectSubject.QuickFight
    {
        get => Character.Combat.QuickFight != 0;
        set => Character.Combat.QuickFight = (byte)(value ? 1 : 0);
    }

    bool IKrynnEffectSubject.AgedSinceFight
    {
        get => Character.AgedSinceFight;
        set => Character.AgedSinceFight = value;
    }

    ushort IKrynnEffectSubject.Age
    {
        get => Character.Identity.Age;
        set => Character.Identity.Age = value;
    }

    int IKrynnEffectSubject.HighestLevel => Character.Progression.HighestLevel;

    int IKrynnEffectSubject.ClassLevel(CharacterClass characterClass) => Character.Progression.ClassLevels[(int)characterClass];

    byte IKrynnEffectSubject.Constitution => Character.Abilities[(int)AbilityIndex.Constitution].Current;

    int IKrynnEffectSubject.FrontArmorClass
    {
        get => Character.Combat.FrontArmorClass;
        set => Character.Combat.FrontArmorClass = value;
    }

    int IKrynnEffectSubject.RearArmorClass
    {
        get => Character.Combat.RearArmorClass;
        set => Character.Combat.RearArmorClass = value;
    }

    byte IKrynnEffectSubject.BaseThac0 => Character.Combat.BaseThac0;

    byte IKrynnEffectSubject.AdjustedThac0
    {
        get => Character.Combat.AdjustedThac0;
        set => Character.Combat.AdjustedThac0 = value;
    }

    int IKrynnEffectSubject.StrengthToHitAdjustment => CharacterStats.StrToHitAdjust(Character);

    int IKrynnEffectSubject.StrengthDamageAdjustment => CharacterStats.StrDamageAdjust(Character);
}
