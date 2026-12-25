using Krynn.Core.Moons;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// cbtacts.pas MakeAttack and its callers (SweepAttack, GuardersAttack, AttacksOfOpportunity) for CoK. The rolls, damage and
/// flanking are the shared <see cref="AttackRules{TCreature}"/>, answered by <see cref="CombatAttackHost"/>.
/// </summary>
public sealed class CombatAttackCommand
{
    private readonly IRandom random;
    internal IRandom Random => random;

    private readonly IRobeMoonSource? moon;

    public CombatAttackCommand(IRandom random, IRobeMoonSource? moon = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.moon = moon;
    }

    /// <summary>One swing that deals a given damage, for a creature with no configured weapon.</summary>
    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        ValidateAttack(session, attacker, defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(damage, byte.MaxValue);
        // cbtacts.pas:899 MakeAttack.
        session.ExtendRoundLimit();
        var host = new CombatAttackHost(session, random);
        var rules = new AttackRules<CombatantState>(host, random);
        // cbtacts.pas:913.
        attacker.Target = defender;
        host.PrepareAttack(attacker, defender);
        var fromBehind = AttackRules<CombatantState>.IsFlanked(attacker, defender);
        var manner = rules.IsBackstab(attacker, defender)
            ? AttackManner.Backstab
            : fromBehind ? AttackManner.FromBehind : AttackManner.Normal;
        var hit = rules.RollToHit(
            attacker,
            defender,
            fromBehind ? host.RearDefense(defender) : host.FrontDefense(defender));
        attacker.EndActions();
        if (hit)
        {
            host.HitLanded(attacker, defender);
            host.SetFixedDamage(attacker, defender, damage);
            host.ProcessResult(attacker, defender, manner, (byte)host.Damage, (byte)host.Damage, true);
            if (defender.IsInPlay && host.Damage > 0)
            {
                host.TriggerHitEffects(attacker, defender, 1);
            }

            attacker.Attacked = true;
            AttackFacing.Note(attacker, defender);
            attacker.Facing = AttackFacing.Toward(attacker, defender);
        }
        else
        {
            host.ProcessResult(attacker, defender, manner, 0, 0, false);
        }

        return host.ToResult(new(true, manner, 1, 0, hit ? (byte)1 : (byte)0, 0), defender);
    }

    /// <summary>
    /// magic.pas:857-864: a spell of range base 255 (a touch spell such as
    /// Shocking Grasp) recalculates the target's stats, runs its condition
    /// 11 (DEFENDER_ARMOR_CLASS) handlers and calls
    /// AttackRoll(curChar, target, target^.acCur[0]) (fxengine.pas:562-587):
    /// the front armor class, with no flank or rear-armor choice.
    /// </summary>
    public bool RollSpellHit(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        // magic.pas:857-864 rolls against whoever was picked, so a touch spell for a friend (Invisibility to Animals) can miss.
        ValidateAttack(session, attacker, defender, melee: false, allowSameSide: true);
        var host = new CombatAttackHost(session, random);
        host.PrepareAttack(attacker, defender);
        var hit = new AttackRules<CombatantState>(host, random)
            .RollToHit(attacker, defender, host.FrontDefense(defender));
        // What the effects printed goes back to the session, for the spell that asked to hand on.
        foreach (var combatEvent in host.Events)
        {
            session.RecordEvent(combatEvent);
        }

        return hit;
    }

    public bool RollNoAttacker(
        CombatantState defender,
        byte sixtyMinusThac0)
    {
        ArgumentNullException.ThrowIfNull(defender);
        var roll = random.Next(1, 20);
        if (roll == 1)
        {
            return false;
        }

        var adjustedRoll = ApplyEffectsWithoutAttacker(defender, roll == 20 ? 100 : roll);
        // fxengine.pas:557: strictly above the stored acCur[0], which is
        // 60 - the decoded FrontArmorClass.
        return adjustedRoll >= 0 &&
            adjustedRoll + sixtyMinusThac0 >
            60 - defender.FrontArmorClass;
    }

    /// <summary>
    /// The defender's condition 16 (25 Invisible, 37 Blinking, 47 and 89 Displaced, fxengine.pas:437-439) on a roll with no attacker.
    /// Scripts make these outside a fight, where there is no <see cref="CombatSession"/> to run the effect engine.
    /// </summary>
    // PORT DEFECT (effhndlr.pas:985-992, 1275): Invisible and EffDwarfGiantDefense read GDVars.curChar, the party member current in the
    // script's context (eclvm.pas:1555). The port does not track it here, so effect 47 never lowers this roll and nobody sees invisible.
    private static int ApplyEffectsWithoutAttacker(CombatantState defender, int roll)
    {
        var character = defender.Character;
        if (character.HasEffect(KnownEffectIds.Invisibility))
        {
            roll -= 4;
        }

        if (character.HasEffect(KnownEffectIds.Blinking) && unchecked((byte)defender.Initiative) == 0)
        {
            roll = -1;
        }

        if (character.HasEffect(KnownEffectIds.Displaced) &&
            roll != 0 &&
            character.TryMarkEffectStrengthBit(KnownEffectIds.Displaced, 0x10))
        {
            roll = -1;
        }

        return roll;
    }

    public CombatAttackResult ExecuteEquipped(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool allowSameSide = false)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        var weapon = attacker.PrimaryWeapon ??
            throw new InvalidOperationException("The combatant has no configured primary weapon.");
        return Execute(
            session,
            attacker,
            defender,
            // The profile's count only caps the first form's swings, so it
            // stays valid when just the second form is left.
            weapon.ToAttackProfile(
                Math.Max(attacker.AttacksLeft1, (byte)1)),
            allowSameSide: allowSameSide);
    }

    /// <summary>
    /// cbtacts.pas:608-652 SweepAttack. Each swept target takes
    /// MakeAttack(att, target, 0, nil) (line 648): no launcher ammunition,
    /// so the damage is the attacker's current profile, a launcher's
    /// included.
    /// </summary>
    /// <param name="profile">The dice, or null for the readied weapon's or the attacker's own.</param>
    /// <returns>Null when the attack is not a sweep.</returns>
    public CombatSweepAttackResult? ExecuteSweep(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile? profile = null)
    {
        profile?.Validate();
        ValidateAttack(session, attacker, defender);

        var targets = CombatSweepRules.SelectTargets(
            attacker,
            defender,
            // cbtacts.pas:623: CountTargets(att, 1), with its effect-91
            // yell-target swap (charhlp.pas:1406-1419).
            session.GetAdjacentEnemyTargets(
                attacker.Character.Identity.Id,
                countTargets: true));
        if (targets.Count == 0)
        {
            return null;
        }

        var attacks = new List<(CombatantState Target, CombatAttackResult Result)>(targets.Count);
        // cbtacts.pas:636: "sweeps" before the per-target attacks.
        var events = new List<CombatEvent>
        {
            new CombatCreatureMessageEvent(
                attacker.Character.Identity.Id,
                "sweeps",
                Pause: true),
        };
        foreach (var target in targets)
        {
            // cbtacts.pas:646-648: curAtt[1] := 1, attackPhase untouched.
            // SOURCE DEFECT: RollAttacks starts at attackPhase, so the
            // first swept target also takes any remaining phase-2 swings;
            // later targets start at phase 1 (line 833).
            AttackFacing.Note(attacker, target);
            attacker.AttacksLeft1 = 1;
            var result = MakeAttack(
                session,
                attacker,
                target,
                fromBehind: false,
                new(session, random, profile));
            attacks.Add((target, result));
            events.AddRange(result.Events);
        }

        attacker.EndActions();
        return new(attacks)
        {
            Events = events,
        };
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind = false,
        bool allowSameSide = false) =>
        ExecuteProfile(session, attacker, defender, profile, fromBehind, allowSameSide);

    internal CombatAttackResult ExecuteRanged(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool allowSameSide = false,
        bool missile = true,
        ItemTypeId? missileType = null) =>
        ExecuteProfile(
            session,
            attacker,
            defender,
            profile,
            fromBehind: false,
            allowSameSide,
            missile,
            missileType);

    private CombatAttackResult ExecuteProfile(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind,
        bool allowSameSide,
        bool missile = false,
        ItemTypeId? missileType = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        ValidateAttack(session, attacker, defender, melee: false, allowSameSide);
        if (attacker is { AttacksLeft1: 0, AttacksLeft2: 0 })
        {
            throw new InvalidOperationException("The attacker has no attacks remaining.");
        }

        // cbtacts.pas:581-588 RecalcAttacksLeft caps the first form's
        // attacks by the ammunition, which the profile's count carries.
        attacker.AttacksLeft1 = Math.Min(attacker.AttacksLeft1, profile.Attacks);
        AttackFacing.Note(attacker, defender);
        return MakeAttack(
            session,
            attacker,
            defender,
            fromBehind,
            new(session, random, profile),
            missile,
            missileType);
    }

    /// <summary>
    /// cbtacts.pas:437-528 AttacksOfOpportunity: a free attack from behind
    /// in the highest form with attacks left, at least one; the attacker
    /// keeps its target (lines 519-522).
    /// </summary>
    public CombatAttackResult ExecuteOpportunity(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        var form = attacker.AttacksLeft2 > 0
            ? 2
            : attacker.AttacksLeft1 > 0 || attacker.Character.Runtime.Attacks != 0 ? 1 : 2;
        if (attacker.AttacksLeft(form) == 0)
        {
            attacker.SetAttacksLeft(form, 1);
        }

        attacker.AttackForm = (byte)form;
        var target = attacker.Target;
        var result = MakeAttack(
            session,
            attacker,
            defender,
            fromBehind: true,
            new(session, random));
        attacker.Target = target;
        return result;
    }

    /// <summary>
    /// cbtacts.pas:384-386 GuardersAttack: the guard is spent, and the
    /// mover becomes the attacker's target.
    /// </summary>
    public CombatAttackResult ExecuteGuard(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        attacker.Guarding = false;
        AttackFacing.Note(attacker, defender);
        return MakeAttack(
            session,
            attacker,
            defender,
            fromBehind: false,
            new(session, random));
    }

    /// <summary>
    /// One MakeAttack call (cbtacts.pas:890-959): the attacker's panel
    /// (lines 898 and 911), the attack frame (910-914), the swings while
    /// an attack is left (921), and the normal frame (955-958).
    /// </summary>
    // PORT DEFECT: for a defender outside the view the source leaves it
    // facing away from its first attacker (cbtacts.pas:900-909); the port has
    // no view here and treats every defender as visible.
    private CombatAttackResult MakeAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind,
        CombatAttackHost host,
        bool missile = false,
        ItemTypeId? missileType = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(defender);
        CombatEvent[] opening =
        [
            new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(attacker)),
            new CombatAttackFrameEvent(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                missile,
                PrimaryMissileType(attacker),
                missileType),
        ];
        session.ExtendRoundLimit();
        AttackFacing.Turn(attacker, defender, fromBehind, defenderVisible: true);
        attacker.Target = defender;
        AttackSummary outcome = default;
        if (attacker is { AttacksLeft1: 0, AttacksLeft2: 0 })
        {
            attacker.EndActions();
        }
        else
        {
            outcome = new AttackRules<CombatantState>(host, random)
                .RollAttacks(attacker, defender, fromBehind);
        }

        var result = host.ToResult(outcome, defender);
        return result with
        {
            Events =
            [
                .. opening,
                .. result.Events,
                new CombatAttackFrameEndedEvent(
                    attacker.Character.Identity.Id),
            ],
        };
    }

    /// <summary>
    /// cbtacts.pas:917-919: a readied primary weapon (equipped[0]) of item
    /// type 28 or 29 flies its own missile after any weapon missile. The
    /// combatant's primary weapon profile stands for equipped[0]: it is
    /// resolved from the readied weapon (CombatWeaponCatalog.Resolve), while
    /// the runtime equipped slots are rebuilt only by inventory changes.
    /// SOURCE DEFECT: the source reads equipped[0]^.itemType without a nil
    /// check, so an attacker with no primary weapon reads through a nil
    /// pointer; the port treats that (an unarmed profile, no item type) as
    /// no second missile.
    /// </summary>
    private static ItemTypeId? PrimaryMissileType(CombatantState attacker) =>
        attacker.PrimaryWeapon?.ItemType is { Value: 28 or 29 } type
            ? type
            : null;

    private static void ValidateAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool melee = true,
        bool allowSameSide = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (!ReferenceEquals(session.Current, attacker))
        {
            throw new InvalidOperationException("Only the current combatant can attack.");
        }
        if (!CombatActionPolicy.CanAttack(attacker))
        {
            throw new InvalidOperationException("The combatant is in no condition to attack.");
        }

        if (session.CanTarget(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id,
                allowSameSide) == false ||
            melee && session.Distance(attacker, defender) != 1)
        {
            throw new InvalidOperationException("The defender is not a valid melee target.");
        }
    }
}
