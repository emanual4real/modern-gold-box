using ModernGoldBox.Core.Combat.Effects;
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

    CreatureStatus IHealable.Status
    {
        get => Character.Status;
        set => Character.Status = value;
    }

    bool IHealable.InPlay
    {
        get => Character.Enabled;
        set => Character.Enabled = value;
    }

    byte IHealable.HitPoints
    {
        get => Character.HitPoints.Current;
        set => Character.HitPoints.Current = value;
    }

    byte IHealable.MaximumHitPoints => Character.HitPoints.Maximum;

    bool IEffectSubject.OnlyGoesDown => (Character.Identity.ImmunityFlags & 0x08) != 0;

    bool IEffectSubject.IsAnimatedMember => Character.Identity.Npc == AnimatedPlayer;

    Race IKrynnEffectSubject.Race => Character.Identity.Race;

    void IGoldBoxEffectSubject.ForgetPendingSpells()
    {
        if (Character.Spells is { } block)
        {
            Character.Spells = block.With(edit => edit.Memorized = [.. block.Memorized.Where(entry => !entry.Pending)]);
        }
    }

    int IGoldBoxEffectSubject.Alignment => Character.Identity.Alignment;

    byte IGoldBoxEffectSubject.TypeFlags => Character.Identity.TypeFlags;

    byte IGoldBoxEffectSubject.ImmunityFlags => Character.Identity.ImmunityFlags;

    byte IGoldBoxEffectSubject.Npc
    {
        get => Character.Identity.Npc;
        set => Character.Identity.Npc = value;
    }

    bool IGoldBoxEffectSubject.QuickFight
    {
        get => Character.Combat.QuickFight != 0;
        set => Character.Combat.QuickFight = (byte)(value ? 1 : 0);
    }

    bool IGoldBoxEffectSubject.AgedSinceFight
    {
        get => Character.AgedSinceFight;
        set => Character.AgedSinceFight = value;
    }

    ushort IGoldBoxEffectSubject.Age
    {
        get => Character.Identity.Age;
        set => Character.Identity.Age = value;
    }

    int IGoldBoxEffectSubject.HighestLevel => Character.Progression.HighestLevel;

    int IKrynnEffectSubject.ClassLevel(CharacterClass characterClass) => Character.Progression.ClassLevels[(int)characterClass];

    byte IGoldBoxEffectSubject.Constitution => Character.Abilities[(int)AbilityIndex.Constitution].Current;

    int IGoldBoxEffectSubject.FrontArmorClass
    {
        get => Character.Combat.FrontArmorClass;
        set => Character.Combat.FrontArmorClass = value;
    }

    int IGoldBoxEffectSubject.RearArmorClass
    {
        get => Character.Combat.RearArmorClass;
        set => Character.Combat.RearArmorClass = value;
    }

    byte IGoldBoxEffectSubject.BaseThac0 => Character.Combat.BaseThac0;

    byte IGoldBoxEffectSubject.AdjustedThac0
    {
        get => Character.Combat.AdjustedThac0;
        set => Character.Combat.AdjustedThac0 = value;
    }

    int IGoldBoxEffectSubject.StrengthToHitAdjustment => CharacterStats.StrToHitAdjust(Character);

    int IGoldBoxEffectSubject.StrengthDamageAdjustment => CharacterStats.StrDamageAdjust(Character);
}
