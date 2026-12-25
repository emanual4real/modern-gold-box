using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using Krynn.Core.Combat;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatantState : CombatCreature, IKrynnEffectSubject
{
    public CombatantState(
        Character character,
        CombatSide side,
        CombatPosition position,
        bool isPartyMember)
        : base(character ?? throw new ArgumentNullException(nameof(character)))
    {
        Character = character;
        base.Side = side;
        Position = position;
        IsPartyMember = isPartyMember;
        // PORT DEFECT: the source has no movement calculation when a
        // combat record is built; BeginRound (cbtacts.pas:238-255) sets it.
        Movement = CalculateMovementRate();
        PrimaryHalfAttackRate = character.Runtime.Attacks ?? 2;
        SweepTargets = character.Runtime.AttackLevel;
        UndeadLevel = character.Runtime.LevelUndead < 0
            ? (byte)0
            : checked((byte)character.Runtime.LevelUndead);
    }

    public new Character Character { get; }
    /// <summary>arenaLoc x and y, kept in the shared <see cref="CombatCreature.X"/> and <see cref="CombatCreature.Y"/>.</summary>
    public CombatPosition Position
    {
        get => new(X, Y);
        private set
        {
            X = value.X;
            Y = value.Y;
        }
    }
    public bool IsPartyMember { get; }
    /// <summary>combat.spellCast, kept in the shared <see cref="CombatCreature.SpellCast"/> as the shared spell number.</summary>
    public SpellId? QueuedSpell
    {
        get => SpellCast == 0 ? null : new SpellId((ModernGoldBox.Core.Magic.SpellKind)SpellCast);
        set => SpellCast = (byte)(value?.Kind ?? ModernGoldBox.Core.Magic.SpellKind.None);
    }
    public SpellCastSource? QueuedSpellSource { get; set; }

    /// <summary>
    /// Where the effect handlers print their creature messages
    /// (charhlp.pas PrintCreatureMessage); the owning
    /// <see cref="CombatSession"/> sets it so static handler ports need no
    /// session argument. Null for a combatant outside a session.
    /// </summary>
    internal Action<CombatEvent>? EventSink { get; set; }
    public byte PrimaryHalfAttackRate { get; set; } = 2;
    public CombatWeaponProfile? PrimaryWeapon { get; private set; }
    public CharacterId? TargetId => (Target as CombatantState)?.Character.Identity.Id;
    public byte UndeadLevel { get; set; }

    /// <summary>
    /// The equipment part of charhlp.pas RecalcStats for this creature, set
    /// by a session that has an item catalog; null without one.
    /// </summary>
    public Action<Character>? StatsRecalculation { get; set; }

    /// <summary>
    /// Stored acCur[0] 57 (effhndlr.pas:894-895) as a decoded armor class.
    /// </summary>
    public const int ShieldArmorClass = 60 - 57;
    public int FrontArmorClass
    {
        get
        {
            // PORT DEFECT (effhndlr.pas:1331-1336, fxengine.pas:420,
            // cbtacts.pas:816-817): EffCombatBonus (57) raises acCur only
            // from the creature's own condition 10, and the RecalcStats
            // before a defender's condition 11 (57 is not in it) clears
            // that; the port applies 57's -2 whenever the armor class is
            // read, so it also protects a defender. Blind's +4 matches the
            // condition-11 write (effhndlr.pas:1059-1060), read after it.
            var adjusted = GetFrontArmorClass() +
                EffectModifiers.GetModifier(
                    Character,
                    EffectModifierKind.FrontArmorClass);
            // effhndlr.pas:894-895 raises the stored acCur[0] to at least
            // 57; this value is decoded (60 - acCur[0]), so Shield makes
            // the armor class 3 or better.
            return Character.HasEffect(KnownEffectIds.Shield)
                ? Math.Min(adjusted, ShieldArmorClass)
                : adjusted;
        }
    }
    /// <summary>60 less acCur[1].</summary>
    public int RearArmorClass
    {
        get => Character.Runtime.RearArmorClass ?? Character.Progression.BaseArmorClass;
        set => Character.Runtime.RearArmorClass = value;
    }

    /// <summary>hostile: the side is the character's own, so a charm that changes one changes the other.</summary>
    public override CombatSide Side
    {
        get => base.Side;
        set
        {
            base.Side = value;
            Character.Runtime.Hostile = (sbyte)value;
        }
    }

    public CreatureStatus Status
    {
        get => Character.Status;
        set => Character.Status = value;
    }

    public byte HitPoints
    {
        get => Character.CurrentHitPoints;
        set => Character.CurrentHitPoints = value;
    }

    // IKrynnEffectSubject: what the shared effect handlers read and change.
    IReadOnlyList<Effect> IEffectSubject.Effects
    {
        get => ChampionsEffectNodes.Of(Character);
        set => ChampionsEffectNodes.Set(Character, value);
    }

    byte IEffectSubject.SpellResistance => Character.Runtime.MagicResistance;

    bool IEffectSubject.InPlay
    {
        get => Character.InPlay;
        set => Character.InPlay = value;
    }

    byte IEffectSubject.MaximumHitPoints => Character.MaximumHitPoints;

    bool IEffectSubject.OnlyGoesDown => (Character.Runtime.TargetFlags & 0x08) != 0;

    bool IEffectSubject.IsAnimatedMember => Character.Identity.Npc == 0xB3;

    Race IKrynnEffectSubject.Race => Character.Identity.Race;

    int IKrynnEffectSubject.Alignment => Character.Identity.Alignment;

    byte IKrynnEffectSubject.TypeFlags => Character.Identity.CharacterType;

    byte IKrynnEffectSubject.ImmunityFlags => Character.Runtime.TargetFlags;

    byte IKrynnEffectSubject.Npc
    {
        get => Character.Identity.Npc;
        set => Character.Identity.SetNpc(value);
    }

    bool IKrynnEffectSubject.QuickFight
    {
        get => Character.Runtime.QuickFight != 0;
        set => Character.Runtime.QuickFight = value ? (byte)1 : (byte)0;
    }

    ushort IKrynnEffectSubject.Age
    {
        get => Character.Identity.Age;
        set => Character.Identity.Age = value;
    }

    int IKrynnEffectSubject.HighestLevel => Character.Progression.HighestLevel;

    int IKrynnEffectSubject.ClassLevel(CharacterClass characterClass) => Character.Progression.ClassLevels[(int)characterClass];

    byte IKrynnEffectSubject.Constitution => Character.Abilities[Ability.Constitution].Current;

    // The stored one; the property of the same name adds the effects.
    int IKrynnEffectSubject.FrontArmorClass
    {
        get => GetFrontArmorClass();
        set => Character.Runtime.FrontArmorClass = value;
    }

    byte IKrynnEffectSubject.BaseThac0 => Character.Progression.BaseThac0;

    byte IKrynnEffectSubject.AdjustedThac0
    {
        get => Character.Runtime.AdjustedThac0 ?? Character.Progression.BaseThac0;
        set => Character.Runtime.AdjustedThac0 = value;
    }

    int IKrynnEffectSubject.StrengthToHitAdjustment => CharacterCombatAdjustments.StrengthToHit(Character);

    int IKrynnEffectSubject.StrengthDamageAdjustment => CharacterCombatAdjustments.StrengthDamage(Character);

    /// <summary>The effect engine of the session the creature fights in; null outside one.</summary>
    internal Func<ChampionsEffectEngine>? EffectEngine { get; set; }

    /// <summary>
    /// fxengine.pas:687-697 RemoveEffectsHp0; a berserk member of the party that the computer played is the player's again.
    /// </summary>
    internal IReadOnlyList<EffectId> RemoveHitPointZeroEffects()
    {
        var removed = Character.RemoveHitPointZeroEffects(effect => CombatEffectLifecycleService.ApplyRemoval(this, effect));
        if (Character.Identity.Npc == 0xB3 && Character.HasEffect(KnownEffectIds.Berserk))
        {
            Side = CombatSide.Player;
        }

        return removed;
    }

    /// <summary>charhlp.pas RecalcStats; nothing without an item catalog.</summary>
    internal void RecalculateStats() => StatsRecalculation?.Invoke(Character);

    public bool IsInPlay => Character.InPlay;
    private static EffectModifierService EffectModifiers { get; } = new();

    public int GetRearArmorClass() =>
        RearArmorClass +
        EffectModifiers.GetModifier(
            Character,
            EffectModifierKind.RearArmorClass);

    public int EffectiveThac0 =>
        Character.Runtime.AdjustedThac0 ??
        Character.Progression.BaseThac0;

    /// <summary>The movement of a round, in half steps; the zone's modifier is a byte, as the source stores the sum.</summary>
    public byte CalculateMovementRate(ushort partyMovementModifier = 0) =>
        CombatMovementRules.HalfSteps(
            CharacterMovement.Current(Character),
            Side,
            unchecked((byte)partyMovementModifier));

    public void MoveTo(CombatPosition position) => Position = position;

    public void SetSide(CombatSide side)
    {
        if (!Enum.IsDefined(side))
        {
            throw new ArgumentOutOfRangeException(nameof(side));
        }
        Side = side;
    }

    public void EndRound()
    {
        if (Character.Status != CreatureStatus.Dying)
        {
            return;
        }

        DyingTurns++;
        if (DyingTurns > 9)
        {
            Character.Status = CreatureStatus.Dead;
        }
    }

    /// <summary>
    /// Silence has blocked casting and item use this round; the panel shows
    /// "(Silenced)".
    /// </summary>
    public bool SilenceBlocked { get; set; }

    public void ClearTransientState()
    {
        SilenceBlocked = false;
        QueuedSpell = null;
        QueuedSpellSource = null;
        CanCast = false;
        CanUseItem = false;
        Initiative = 0;
        AttackForm = 0;
        AttacksLeft1 = 0;
        AttacksLeft2 = 0;
        SweepTargets = 0;
        Movement = 0;
        Guarding = false;
        Attacked = false;
        Target = null;
        DyingTurns = 0;
        AttacksTaken = 0;
        TurnAttempts = 0;
        AttackAngles = 0;
        Fleeing = false;
        Panicked = false;
        AiStance = 0;
    }

    public bool TryGuard()
    {
        if (Panicked)
        {
            return Guard();
        }

        if (!CombatActionPolicy.CanGuard(this))
        {
            return false;
        }

        return Guard();
    }

    public bool Guard()
    {
        EndActions();
        Guarding = !Panicked;
        return true;
    }

    public bool EndActions()
    {
        Initiative = 0;
        QueuedSpell = null;
        QueuedSpellSource = null;
        Guarding = false;
        Movement = 0;
        return true;
    }

    public void SetPrimaryWeapon(CombatWeaponProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        PrimaryWeapon = profile;
        PrimaryHalfAttackRate = GetPrimaryHalfAttackRate(
            useRangedWeaponRate: true);
    }

    internal byte GetPrimaryHalfAttackRate(bool useRangedWeaponRate) =>
        useRangedWeaponRate &&
        PrimaryWeapon is { Range: > 1, Ranged: true } weapon
            ? Math.Max(weapon.HalfAttackRate, (byte)2)
            : Character.Runtime.Attacks ?? 2;

    public byte GetAttacksRemaining(int phase)
    {
        ValidatePhase(phase);
        return phase == 1 ? AttacksLeft1 : AttacksLeft2;
    }

    internal void SetAttacksRemaining(int phase, byte attacks)
    {
        ValidatePhase(phase);
        if (phase == 1)
        {
            AttacksLeft1 = attacks;
        }
        else
        {
            AttacksLeft2 = attacks;
        }
    }

    public bool ConsumeAttack(int phase)
    {
        var left = GetAttacksRemaining(phase);
        if (left == 0)
        {
            return false;
        }

        SetAttacksRemaining(phase, (byte)(left - 1));
        return true;
    }

    private int GetFrontArmorClass() =>
        Character.Runtime.FrontArmorClass ??
        Character.Progression.BaseArmorClass;

    private static void ValidatePhase(int phase)
    {
        if (phase is < 1 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(phase));
        }
    }
}
