using ModernGoldBox.Core;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatantState : CombatCreature
{
    private readonly byte[] attacksRemaining = new byte[2];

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
        RearArmorClass =
            character.Runtime.RearArmorClass ??
            character.Progression.BaseArmorClass;
        // PORT DEFECT: the source has no movement calculation when a
        // combat record is built; BeginRound (cbtacts.pas:238-255) sets it.
        // The port seeds Movement here without condition 18's Haste aging,
        // so the first real trigger still ages and prints 'ages'.
        Movement = CalculateRoundMovement(
            character,
            0,
            applyAging: false);
        PrimaryHalfAttackRate = character.Runtime.Attacks ?? 2;
        SecondaryHalfAttackRate = character.Runtime.SecondaryAttacks;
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
    public int InitiativeModifier { get; set; }
    public byte PrimaryHalfAttackRate { get; set; } = 2;
    public byte SecondaryHalfAttackRate { get; set; }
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
    public int RearArmorClass { get; set; }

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

    public byte CalculateMovementRate(ushort partyMovementModifier = 0) =>
        CalculateRoundMovement(
            Character,
            Side == CombatSide.Player ? partyMovementModifier : (ushort)0,
            onAged: () => EventSink?.Invoke(
                new CombatCreatureMessageEvent(
                    Character.Identity.Id,
                    "ages",
                    Pause: true)));

    public static byte CalculateRoundMovement(
        Character character,
        ushort partyMovementModifier = 0,
        Action? onAged = null,
        bool applyAging = true)
    {
        ArgumentNullException.ThrowIfNull(character);
        // Pascal assigns the word-sized zone sum back to a byte before range validation.
        var movement = unchecked((byte)(
            EffectiveMovement(character) + partyMovementModifier));
        if (movement is < 1 or > 96)
        {
            movement = 1;
        }

        var halfSteps = checked((byte)(movement * 2));
        return checked((byte)CombatEffectConditionService
            .ApplyRateCondition(
            character,
            halfSteps,
            EffectModifierKind.MovementRate,
            onAged,
            applyAging));
    }

    public void MoveTo(CombatPosition position) => Position = position;

    public void SetSide(CombatSide side)
    {
        if (!Enum.IsDefined(side))
        {
            throw new ArgumentOutOfRangeException(nameof(side));
        }
        base.Side = side;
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
        attacksRemaining[0] = 0;
        attacksRemaining[1] = 0;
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
        return attacksRemaining[phase - 1];
    }

    internal void SetAttacksRemaining(int phase, byte attacks)
    {
        ValidatePhase(phase);
        attacksRemaining[phase - 1] = attacks;
    }

    public void ResetAttacks(
        int round,
        byte? primaryHalfAttackRate = null,
        byte? secondaryHalfAttackRate = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(round);
        attacksRemaining[0] = AttacksFromRate(primaryHalfAttackRate ?? PrimaryHalfAttackRate, round);
        attacksRemaining[1] = AttacksFromRate(
            secondaryHalfAttackRate ?? SecondaryHalfAttackRate,
            round);
    }

    public void RecalculatePrimaryAttacks(
        int round,
        byte primaryHalfAttackRate,
        byte? ammunitionLimit = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(round);
        var attacks = AttacksFromRate(primaryHalfAttackRate, round);
        if (ammunitionLimit is { } limit &&
            limit > 0 &&
            limit < attacks)
        {
            attacks = limit;
        }

        var previous = attacksRemaining[0];
        if (!Attacked || attacks < previous)
        {
            attacksRemaining[0] = attacks;
        }
        else
        {
            attacksRemaining[0] = previous;
        }
    }

    public bool ConsumeAttack(int phase)
    {
        ValidatePhase(phase);
        var index = phase - 1;
        if (attacksRemaining[index] == 0)
        {
            return false;
        }

        attacksRemaining[index]--;
        return true;
    }

    public static byte AttacksFromRate(byte halfAttackRate, int round)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(round);
        var adjusted = halfAttackRate;
        if ((round & 1) == 1)
        {
            // Pascal increments the byte before halving, so 255 wraps on odd rounds.
            adjusted = unchecked((byte)(adjusted + 1));
        }

        return checked((byte)(adjusted / 2));
    }

    public static byte CalculateRoundMovement(byte movementBase) =>
        checked((byte)((movementBase is >= 1 and <= 96 ? movementBase : 1) * 2));

    private static byte EffectiveMovement(Character character) =>
        character.Runtime.CurrentMovement ??
        character.Progression.MovementBase;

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
