using Krynn.Core.Moons;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAttackCommand
{
    private readonly EffectModifierService effects = new();
    private readonly IRandom random;
    internal IRandom Random => random;

    private readonly IRobeMoonSource? moon;

    public CombatAttackCommand(IRandom random, IRobeMoonSource? moon = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.moon = moon;
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        return ExecuteSingle(session, attacker, defender, damage, consumeActions: true);
    }

    /// <summary>
    /// magic.pas:857-864: a spell of range base 255 (a touch spell such as
    /// Shocking Grasp) recalculates the target's stats, runs its condition
    /// 11 (DEFENDER_ARMOR_CLASS) handlers and calls
    /// AttackRoll(curChar, target, target^.acCur[0]) (fxengine.pas:562-587).
    /// </summary>
    public bool RollSpellHit(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ValidateAttack(
            session,
            attacker,
            defender,
            melee: false);
        // magic.pas:858-859.
        CombatEffectLifecycleService.PrepareDefenderArmorClass(defender);
        // fxengine.pas:567 RemoveInvisibility(attacker): CastSpell already
        // removed it before the handler ran (magic.pas:969).
        var roll = random.Next(1, 20);
        // fxengine.pas:569: a natural 1 misses before any condition runs.
        if (roll == 1)
        {
            return false;
        }

        // fxengine.pas:570-572: 20 counts as 100, then the attacker's
        // condition 10 and the defender's condition 16 adjust gAttackRoll
        // in that order. The defender's condition 11 handlers ran first
        // (magic.pas:859), but their gAttackRoll changes (Blind -4,
        // protection from evil/good -2, effhndlr.pas:809-825, 1056-1058)
        // are overwritten by line 568's RollDice; only their armor-class
        // changes (Blind's acCur[0] - 4) last, and FrontArmorClass carries
        // those.
        // PORT DEFECT: effect 7's condition-10 handler
        // (effhndlr.pas:784-806) measures the distance to the caster's
        // combat target (combatAddr^.target), which a cast need not have
        // set to this spell target; the port measures to this defender.
        // EffDragonSlayer (effhndlr.pas:1637-1643) reads that target too.
        TriggerAttackRollDraws(attacker, defender, roll);
        var adjusted = unchecked((sbyte)
            CombatEffectConditionService
                .ApplyDefenderAttackRollCondition(
                    defender,
                    attacker.Character,
                    roll,
                    attackerModifier:
                        CombatEffectConditionService
                            .ApplyAttackerAttackRollCondition(
                                attacker.Character,
                                defender.Character,
                                CombatTargetOf(session, attacker))));
        // Unimplemented: fxengine.pas:573-582 adds zone1's modPartyThac0
        // (a player attacker) or modMonThac0 (otherwise); the light-level
        // cases never match. The port takes both as 0.
        // fxengine.pas:583-585: a negative gAttackRoll (ShortInt) misses;
        // the target is acCur[0], the front armor class, with no flank or
        // rear-armor choice (60 - FrontArmorClass is the stored acCur[0]).
        return adjusted >= 0 &&
            adjusted + attacker.EffectiveThac0 >=
                60 - defender.FrontArmorClass;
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

        var adjustedRoll = roll == 20 ? 100 : roll;
        adjustedRoll =
            CombatEffectConditionService
                .ApplyDefenderAttackRollCondition(
                    defender,
                    null,
                    adjustedRoll);
        // fxengine.pas:548-559 AttackRollNoAttacker runs only the defender's
        // condition 16; the defender's own attack modifiers (condition 10)
        // do not apply.
        // PORT DEFECT (effhndlr.pas:1275): EffDwarfGiantDefense reads
        // GDVars.curChar^.charType, the party member current in the ECL
        // script's context (eclvm.pas:1555). The port does not track
        // curChar and passes no attacker, so effect 47 never lowers this
        // roll; Invisibility likewise sees no Detect Invisibility.
        // fxengine.pas:557: strictly above the stored acCur[0], which is
        // 60 - the decoded FrontArmorClass.
        return adjustedRoll >= 0 &&
            adjustedRoll + sixtyMinusThac0 >
            60 - defender.FrontArmorClass;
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
            // cbtacts.pas:921: MakeAttack attacks while curAtt[1] or
            // curAtt[2] is nonzero. The profile's count only caps the
            // phase-1 swings, so it stays valid when just phase 2 is left.
            weapon.ToAttackProfile(
                Math.Max(attacker.GetAttacksRemaining(1), (byte)1)),
            allowSameSide: allowSameSide);
    }

    /// <summary>
    /// cbtacts.pas:608-652 SweepAttack with the attacker's own damage. Each
    /// swept target takes MakeAttack(att, target, 0, nil) (line 648): no
    /// launcher ammunition, so the damage is CalcWeaponDamage's current
    /// profile (cbtacts.pas:272-278, curRolls/curDice/curMod[1]). That is
    /// the readied primary weapon's profile, a launcher's included, or
    /// with none configured the runtime current profile.
    /// </summary>
    public CombatSweepAttackResult? ExecuteSweep(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        var profile = attacker.PrimaryWeapon?.ToAttackProfile(1) ??
            CurrentDamageProfile(attacker.Character);
        if (profile is null)
        {
            // Unimplemented: the sweep for a runtime current profile with no damage
            // rolls or fewer than two sides, which is not a valid CombatAttackProfile.
            // The source rolls curMod[1] (plus one per roll for a zero-sided die;
            // cbtacts.pas:272-278).
            return null;
        }

        return ExecuteSweep(session, attacker, defender, profile);
    }

    private static CombatAttackProfile? CurrentDamageProfile(
        Character character)
    {
        // Pascal curRolls/curDice/curMod[1] are runtime index 0.
        var rolls = character.Runtime.CurrentRolls[0];
        var dice = character.Runtime.CurrentDice[0];
        return rolls == 0 || dice < 2
            ? null
            : new(
                1,
                rolls,
                dice,
                character.Runtime.CurrentModifiers[0]);
    }

    public CombatSweepAttackResult? ExecuteSweep(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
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

        var attacks = new List<(CombatantState Target, CombatAttackResult Result)>(
            targets.Count);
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
            attacker.SetAttacksRemaining(1, 1);
            attacks.Add((
                target,
                ExecuteInternal(
                    session,
                    attacker,
                    target,
                    profile.WithAttacks(1),
                    fromBehind: false,
                    armorClassPenalty: 0,
                    endActionsWhenSpent: false)));
            events.AddRange(attacks[^1].Result.Events);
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
        bool allowSameSide = false)
    {
        return ExecuteInternal(
            session,
            attacker,
            defender,
            profile,
            fromBehind,
            armorClassPenalty: 0,
            allowSameSide: allowSameSide);
    }

    internal CombatAttackResult ExecuteRanged(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        int armorClassPenalty,
        bool allowSameSide = false,
        bool missile = true,
        ItemTypeId? missileType = null,
        sbyte? damagingItemPlus = null) =>
        ExecuteInternal(
            session,
            attacker,
            defender,
            profile,
            fromBehind: false,
            armorClassPenalty,
            allowSameSide: allowSameSide,
            missile: missile,
            missileType: missileType,
            damagingItemPlus: damagingItemPlus);

    /// <summary>
    /// One MakeAttack call (cbtacts.pas:890-959): its swings' events
    /// between the attack frame and the return to the normal frame.
    /// </summary>
    private CombatAttackResult ExecuteInternal(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind,
        int armorClassPenalty,
        bool endActionsWhenSpent = true,
        bool allowSameSide = false,
        bool missile = false,
        sbyte? damagingItemPlus = null,
        ItemTypeId? missileType = null) =>
        WithAttackFrame(
            session,
            () => RollInternal(
                session,
                attacker,
                defender,
                profile,
                fromBehind,
                armorClassPenalty,
                endActionsWhenSpent,
                allowSameSide,
                damagingItemPlus),
            attacker,
            defender,
            missile,
            missileType);

    /// <summary>
    /// cbtacts.pas:898 and 911: panelDirty := 1 and CombatPrintCreatureInfo
    /// for the attacker, read before the swings; then the attack frame
    /// (910-914), the swings, and the normal frame (955-958). Line 899
    /// also moves the round limit to 15 rounds past the current one; it is
    /// applied once the attack has passed the port's argument checks, which
    /// is the same state since the round number cannot change meanwhile.
    /// </summary>
    private static CombatAttackResult WithAttackFrame(
        CombatSession session,
        Func<CombatAttackResult> roll,
        CombatantState attacker,
        CombatantState defender,
        bool missile,
        ItemTypeId? missileType)
    {
        var info = new CombatCreatureInfoEvent(
            CombatCreatureInfoSnapshot.Capture(attacker));
        var frame = new CombatAttackFrameEvent(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id,
            missile,
            PrimaryMissileType(attacker),
            missileType);
        var result = roll();
        session.ExtendRoundLimit();
        return result with
        {
            Events =
            [
                info,
                frame,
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

    private CombatAttackResult RollInternal(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind,
        int armorClassPenalty,
        bool endActionsWhenSpent,
        bool allowSameSide,
        sbyte? damagingItemPlus)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        ValidateAttack(
            session,
            attacker,
            defender,
            melee: false,
            allowSameSide);
        while (attacker.AttackPhase > 1 &&
            attacker.GetAttacksRemaining(attacker.AttackPhase) == 0)
        {
            attacker.AttackPhase--;
        }

        // cbtacts.pas:921: MakeAttack calls RollAttacks only while
        // curAtt[1] or curAtt[2] is nonzero.
        if (attacker.GetAttacksRemaining(1) == 0 &&
            attacker.GetAttacksRemaining(2) == 0)
        {
            throw new InvalidOperationException("The attacker has no attacks remaining.");
        }

        var attacks = 0;
        var phaseOneAttacks = 0;
        var hits = 0;
        var missilesAvoided = 0;
        var damageRolled = 0;
        var damageApplied = 0;
        var lastAttackRoll = 0;
        var weaponDisarmed = false;
        ItemId? disarmedItemId = null;
        var targetParalyzed = false;
        var defenderStatus = defender.Character.Status;
        var overkill = defender.Overkill;
        SpellId? spellInterrupted = null;
        session.RecordAttackDirection(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id);
        TurnForAttack(attacker, defender, fromBehind);

        attacker.Target = defender.Character.Identity.Id;
        attacker.MadeAttack = true;
        var events = new List<CombatEvent>();
        if (CombatActionPolicy.IsHelpless(defender))
        {
            return SlayHelpless(
                session,
                attacker,
                defender,
                endActionsWhenSpent,
                events);
        }
        // cbtacts.pas:816-817.
        CombatEffectLifecycleService.PrepareDefenderArmorClass(defender);
        var backstab = IsBackstab(attacker, defender);
        // cbtacts.pas:818-828: `defense` is read once, after condition 11,
        // and every swing compares against it.
        // cbtacts.pas:977-984 ApplyRangePenalty raises the stored acCur
        // value, the number to reach; the decoded armor class drops.
        var defense = checked(
            EffectiveArmorClass(attacker, defender, fromBehind, backstab) -
            armorClassPenalty);
        // cbtacts.pas RollAttacks: atkType 1 from behind, 2 backstab.
        var manner = Manner(attacker, defender, fromBehind, backstab);
        var anyHit = false;
        // cbtacts.pas:830-858: every phase from attackPhase down to 1,
        // swinging while curAtt[phase] > 0 and the defender is not down;
        // attackPhase follows the phase of each swing (line 833).
        // The profile's attack count caps the phase-1 swings: the
        // ranged command's ammunition limit, which the source applies to
        // curAtt[1] in RecalcAttacksLeft (lines 581-588).
        var startPhase = attacker.AttackPhase;
        for (var phase = startPhase; phase >= 1; phase--)
        {
            while (attacker.GetAttacksRemaining(phase) > 0 &&
                defender.IsInPlay &&
                (phase != 1 || phaseOneAttacks < profile.Attacks))
            {
                _ = attacker.ConsumeAttack(phase);
                attacker.AttackPhase = (byte)phase;
                if (phase == 1)
                {
                    phaseOneAttacks++;
                }

                SwingOnce();
            }
        }

        void SwingOnce()
        {
            RemoveInvisibility(attacker.Character);
            attacks++;
            if (!AttackRoll(
                session,
                attacker,
                defender,
                defense,
                out lastAttackRoll))
            {
                return;
            }

            anyHit = true;
            events.Add(new CombatSoundEvent(CombatSoundCue.Hit));
            // cbtacts.pas:274-276: CalcWeaponDamage rolls curRolls/
            // curDice/curMod[phase], so a phase-2 swing uses the
            // creature's second damage profile.
            var damageProfile = ResolvePhaseDamageProfile(
                attacker,
                attacker.AttackPhase,
                attacker.PrimaryWeapon,
                profile,
                defender);
            // SOURCE DEFECT: currentDamage is a Pascal Byte. A negative
            // expression wraps before the source's ineffective < 0 test.
            var weaponRoll = unchecked((byte)(
                Roll(
                    damageProfile.Dice,
                    damageProfile.Sides) +
                damageProfile.Modifier +
                effects.GetModifier(
                    attacker.Character,
                    EffectModifierKind.WeaponDamage)));
            // fxengine.pas:388: condition 4 follows the weapon dice
            // (cbtacts.pas:274-279), and effect 7 runs before effect 75,
            // so its die is drawn between them.
            var setAttackReplacement =
                TriggerSetAttackDamage(attacker, defender);
            var damage = unchecked((byte)(
                CombatEffectConditionService.ApplyWeaponDamageCondition(
                    attacker.Character,
                    weaponRoll,
                    defender.Character,
                    DragonSlayerReplacement(attacker.Character, defender.Character),
                    setAttackReplacement)));
            // cbtacts.pas:280-285: the backstab multiplier follows the
            // defender's condition-5 effects, so ApplyDamage applies it.
            var backstabMultiplier = backstab
                ? BackstabMultiplier(attacker)
                : 1;

            if (TryDisrupt(
                session,
                attacker,
                defender,
                damage,
                events,
                damagingItemPlus,
                out var disruptedMissileAvoided))
            {
                if (disruptedMissileAvoided)
                {
                    // effhndlr.pas:1213-1214 AvoidMissile: gAttackRoll := -1;
                    // its Dec(hitsMade[1]) undoes a hit this swing did not
                    // count.
                    missilesAvoided++;
                    lastAttackRoll = -1;
                }
                return;
            }

            hits++;
            // DamageRolled reports the rolled damage with the backstab
            // multiplier, before the defender's effects.
            damageRolled += unchecked((byte)(damage * backstabMultiplier));
            var damageResult = ApplyDamage(
                session,
                attacker,
                defender,
                damage,
                manner,
                events,
                damagingItemPlus,
                backstabMultiplier);
            if (damageResult.MissileAvoided)
            {
                // effhndlr.pas:1213-1214 AvoidMissile: gAttackRoll := -1
                // and Dec(hitsMade[1]); anyHit stays set (cbtacts.pas:845),
                // so the swing still prints its 0-point hit, not a miss.
                hits--;
                missilesAvoided++;
                lastAttackRoll = -1;
            }
            if (damageResult.DisarmedItemId is { } itemId)
            {
                disarmedItemId = itemId;
                weaponDisarmed = true;
            }
            damageApplied += damageResult.Applied;
            spellInterrupted ??= damageResult.SpellInterrupted;
            targetParalyzed |= damageResult.TargetParalyzed;
            defenderStatus = defender.Character.Status;
            overkill = defender.Overkill;
            // Unimplemented: an attacker put out of play during the swing (for
            // example by Zap Attacker) has its phase's attacks zeroed and its actions
            // ended (cbtacts.pas:853-856, 870-872); the port keeps swinging. SOURCE
            // DEFECT to preserve then: the for loop's bounds are fixed on entry, so
            // startPhase := 0 does not stop a lower phase's swings.
        }

        if (!anyHit)
        {
            // cbtacts.pas RollAttacks: no swing hit, so one miss line.
            AddMiss(attacker, defender, manner, events);
        }
        EndActionsWhenSpent(attacker, endActionsWhenSpent);
        return new(
            hits > 0,
            lastAttackRoll,
            damageRolled,
            damageApplied,
            defenderStatus,
            overkill,
            attacks,
            hits,
            backstab,
            SpellInterrupted: spellInterrupted,
            WeaponDisarmed: weaponDisarmed,
            DisarmedItemId: disarmedItemId,
            TargetParalyzed: targetParalyzed,
            MissilesAvoided: missilesAvoided)
        {
            PhaseOneAttacksAttempted = phaseOneAttacks,
            Events = events,
        };
    }

    private static void EndActionsWhenSpent(
        CombatantState attacker,
        bool endActionsWhenSpent)
    {
        if (endActionsWhenSpent &&
            attacker.GetAttacksRemaining(1) == 0 &&
            attacker.GetAttacksRemaining(2) == 0)
        {
            attacker.Initiative = 0;
            attacker.Movement = 0;
            attacker.QueuedSpell = null;
            attacker.QueuedSpellSource = null;
        }
    }

    /// <summary>
    /// cbtacts.pas:795-805 RollAttacks, helpless branch: the hit sound, one attack
    /// counted, ProcessAttackResult with manner 3, damage hpCur + 5 and
    /// shown damage 1, invisibility removed, and both attack phases
    /// emptied, which ends the attacker's actions.
    /// </summary>
    private CombatAttackResult SlayHelpless(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool endActionsWhenSpent,
        List<CombatEvent> events)
    {
        events.Add(new CombatSoundEvent(CombatSoundCue.Hit));
        // SOURCE DEFECT: hpCur + 5 is passed as a Byte, so a defender with
        // 251 or more hit points takes the wrapped 0-4 damage.
        var damage = unchecked((byte)(
            defender.Character.CurrentHitPoints + 5));
        _ = attacker.ConsumeAttack(attacker.AttackPhase);
        var outcome = ProcessAttackResult(
            session,
            attacker,
            defender,
            CombatAttackManner.SlayHelpless,
            damage,
            shownDamage: 1,
            weaponModifiers: false,
            events);
        RemoveInvisibility(attacker.Character);
        attacker.SetAttacksRemaining(1, 0);
        attacker.SetAttacksRemaining(2, 0);
        EndActionsWhenSpent(attacker, endActionsWhenSpent);
        return new(
            true,
            0,
            damage,
            outcome.Damage.Applied,
            defender.Character.Status,
            defender.Overkill,
            AttacksAttempted: 1,
            Hits: 1,
            EffectsRemoved: outcome.Damage.EffectsRemoved,
            SpellInterrupted: outcome.Damage.SpellInterrupted,
            WeaponDisarmed: outcome.Condition?.DisarmedItemId is not null,
            DisarmedItemId: outcome.Condition?.DisarmedItemId)
        {
            Events = events,
        };
    }

    private static void AddMiss(
        CombatantState attacker,
        CombatantState defender,
        CombatAttackManner manner,
        List<CombatEvent> events)
    {
        events.Add(new CombatSoundEvent(CombatSoundCue.Miss));
        events.Add(new CombatAttackEvent(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id,
            manner,
            Hit: false,
            ShownDamage: 0,
            // cbtacts.pas:334 checks the status on a miss too.
            DefenderGone: defender.Character.Status == CreatureStatus.Gone));
    }

    private static CombatAttackManner Manner(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind,
        bool backstab) =>
        backstab
            ? CombatAttackManner.Backstab
            : IsFromBehind(attacker, defender, fromBehind)
                ? CombatAttackManner.FromBehind
                : CombatAttackManner.Normal;

    private CombatAttackResult ExecuteSingle(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        bool consumeActions)
    {
        ValidateAttack(session, attacker, defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(damage, byte.MaxValue);
        // cbtacts.pas:899 MakeAttack.
        session.ExtendRoundLimit();
        RemoveInvisibility(attacker.Character);
        // cbtacts.pas:816-817.
        CombatEffectLifecycleService.PrepareDefenderArmorClass(defender);
        var hit = AttackRoll(
            session,
            attacker,
            defender,
            EffectiveArmorClass(attacker, defender, fromBehind: false),
            out var roll);
        if (consumeActions)
        {
            attacker.Initiative = 0;
            attacker.Movement = 0;
            attacker.QueuedSpell = null;
            attacker.QueuedSpellSource = null;
        }

        var events = new List<CombatEvent>();
        var manner = Manner(
            attacker,
            defender,
            fromBehind: false,
            IsBackstab(attacker, defender));
        if (!hit)
        {
            AddMiss(attacker, defender, manner, events);
            return new(
                false,
                roll,
                damage,
                0,
                defender.Character.Status,
                defender.Overkill,
                Hits: 0)
            {
                Events = events,
            };
        }

        events.Add(new CombatSoundEvent(CombatSoundCue.Hit));
        var damageResult = ApplyDamage(
            session,
            attacker,
            defender,
            damage,
            manner,
            events);
        attacker.Target = defender.Character.Identity.Id;
        attacker.MadeAttack = true;
        session.RecordAttackDirection(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id);
        return new(
            true,
            roll,
            damage,
            damageResult.Applied,
            defender.Character.Status,
            defender.Overkill,
            Hits: 1,
            Backstab: IsBackstab(attacker, defender),
            EffectsRemoved: damageResult.EffectsRemoved,
            WeaponDisarmed: damageResult.DisarmedItemId is not null,
            DisarmedItemId: damageResult.DisarmedItemId,
            TargetParalyzed: damageResult.TargetParalyzed)
        {
            Events = events,
        };
    }

    public CombatAttackResult ExecuteOpportunity(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender) =>
        ExecuteFreeAttack(session, attacker, defender, fromBehind: true);

    public CombatAttackResult ExecuteGuard(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender) =>
        ExecuteFreeAttack(session, attacker, defender, fromBehind: false);

    /// <summary>
    /// GuardersAttack and AttacksOfOpportunity call MakeAttack
    /// (cbtacts.pas:385-386, 520).
    /// </summary>
    private CombatAttackResult ExecuteFreeAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind) =>
        WithAttackFrame(
            session,
            () => RollFreeAttack(session, attacker, defender, fromBehind),
            attacker,
            defender,
            missile: false,
            missileType: null);

    private CombatAttackResult RollFreeAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        if (!session.CanTarget(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id))
        {
            throw new InvalidOperationException("The defender is not a valid free-attack target.");
        }

        var weapon = attacker.PrimaryWeapon ??
            throw new InvalidOperationException("The combatant has no configured primary weapon.");
        var phase = attacker.Character.Runtime.Attacks == 0 ? 2 : 1;
        if (attacker.GetAttacksRemaining(1) > 0)
        {
            phase = 1;
        }

        if (attacker.GetAttacksRemaining(2) > 0)
        {
            phase = 2;
        }

        attacker.AttackPhase = (byte)phase;
        var previousTarget = attacker.Target;
        // cbtacts.pas:816-817: a guard or opportunity attack is a
        // MakeAttack too (lines 386, 520).
        CombatEffectLifecycleService.PrepareDefenderArmorClass(defender);
        // cbtacts.pas:385-386: a guard attack counts, hit or miss, before
        // MakeAttack. An opportunity attack does not count (line 520).
        if (!fromBehind)
        {
            session.RecordAttackDirection(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id);
        }

        TurnForAttack(attacker, defender, fromBehind);
        var backstab = IsBackstab(attacker, defender);
        // cbtacts.pas:818-828: `defense` is read once, after condition 11.
        var defense = EffectiveArmorClass(
            attacker,
            defender,
            fromBehind,
            backstab);
        var events = new List<CombatEvent>();
        var manner = Manner(attacker, defender, fromBehind, backstab);
        var attacksAttempted = 0;
        var hits = 0;
        var anyHit = false;
        var damageRolled = 0;
        var damageApplied = 0;
        var lastAttackRoll = 0;
        var effectsRemoved = new List<EffectId>();
        SpellId? spellInterrupted = null;
        var targetParalyzed = false;
        ItemId? disarmedItemId = null;
        var selectedPhaseAttacks = attacker.GetAttacksRemaining(phase);
        if (selectedPhaseAttacks == 0)
        {
            selectedPhaseAttacks = 1;
        }

        for (var currentPhase = phase;
            currentPhase >= 1 && defender.IsInPlay;
            currentPhase--)
        {
            var remaining = currentPhase == phase
                ? selectedPhaseAttacks
                : attacker.GetAttacksRemaining(currentPhase);
            while (remaining > 0 && defender.IsInPlay)
            {
                if (attacker.GetAttacksRemaining(currentPhase) > 0)
                {
                    _ = attacker.ConsumeAttack(currentPhase);
                }

                remaining--;
                attacker.AttackPhase = (byte)currentPhase;
                attacksAttempted++;
                if (!AttackRoll(
                    session,
                    attacker,
                    defender,
                    defense,
                    out lastAttackRoll))
                {
                    continue;
                }

                events.Add(new CombatSoundEvent(CombatSoundCue.Hit));
                // cbtacts.pas:274-276: the phase of this swing picks
                // curRolls/curDice/curMod[phase].
                var damageProfile = ResolvePhaseDamageProfile(
                    attacker,
                    currentPhase,
                    weapon,
                    weapon.ToAttackProfile(1),
                    defender);
                // cbtacts.pas:274-279 CalcWeaponDamage, as in the ordinary
                // path: currentDamage is a Byte, so a negative roll plus
                // modifier wraps before condition 4 instead of clamping.
                var weaponRoll = unchecked((byte)(
                    Roll(damageProfile.Dice, damageProfile.Sides) +
                    damageProfile.Modifier));
                // fxengine.pas:388: effect 7's die precedes effect 75's.
                var setAttackReplacement =
                    TriggerSetAttackDamage(attacker, defender);
                var damage = (int)unchecked((byte)
                    CombatEffectConditionService.ApplyWeaponDamageCondition(
                        attacker.Character,
                        weaponRoll,
                        defender.Character,
                        DragonSlayerReplacement(attacker.Character, defender.Character),
                        setAttackReplacement));
                // cbtacts.pas:280-285: the backstab multiplier follows the
                // defender's condition-5 effects, so ApplyDamage applies it.
                var backstabMultiplier = backstab
                    ? BackstabMultiplier(attacker)
                    : 1;

                // cbtacts.pas:837: the hit counts for the miss line before
                // CalcWeaponDamage, so a disruption kill prints no miss.
                anyHit = true;
                // Unimplemented: AvoidMissile's Dec(hitsMade[1]) and gAttackRoll := -1
                // (effhndlr.pas:1213-1214). Avoidance needs distance > 1, so only
                // multi-cell footprints could reach it.
                if (TryDisrupt(
                    session,
                    attacker,
                    defender,
                    damage,
                    events,
                    damagingItemPlus: null,
                    out _))
                {
                    continue;
                }

                hits++;
                damageRolled += checked(damage * backstabMultiplier);
                var damageResult = ApplyDamage(
                    session,
                    attacker,
                    defender,
                    damage,
                    manner,
                    events,
                    backstabMultiplier: backstabMultiplier);
                damageApplied += damageResult.Applied;
                effectsRemoved.AddRange(damageResult.EffectsRemoved);
                spellInterrupted ??= damageResult.SpellInterrupted;
                targetParalyzed |= damageResult.TargetParalyzed;
                disarmedItemId ??= damageResult.DisarmedItemId;
            }
        }

        attacker.MadeAttack = true;
        if (!anyHit)
        {
            AddMiss(attacker, defender, manner, events);
        }

        // PORT DEFECT: only AttacksOfOpportunity saves and restores the
        // attacker's target around MakeAttack (cbtacts.pas:519-522).
        // GuardersAttack does not (cbtacts.pas:385-386), so after a guard
        // attack the target stays the guarded creature, as MakeAttack set
        // it (cbtacts.pas:913); the port restores it for both.
        attacker.Target = previousTarget;
        attacker.Guarding = false;
        if (attacker.GetAttacksRemaining(1) == 0 &&
            attacker.GetAttacksRemaining(2) == 0)
        {
            attacker.EndActions();
        }

        return new(
            hits > 0,
            lastAttackRoll,
            damageRolled,
            damageApplied,
            defender.Character.Status,
            defender.Overkill,
            AttacksAttempted: attacksAttempted,
            Hits: hits,
            Backstab: backstab,
            EffectsRemoved: effectsRemoved,
            SpellInterrupted: spellInterrupted,
            WeaponDisarmed: disarmedItemId is not null,
            DisarmedItemId: disarmedItemId,
            TargetParalyzed: targetParalyzed)
        {
            Events = events,
        };
    }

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
            melee && !IsAdjacent(attacker.Position, defender.Position))
        {
            throw new InvalidOperationException("The defender is not a valid melee target.");
        }
    }

    /// <summary>
    /// fxengine.pas:562-586 AttackRoll for a weapon swing (cbtacts.pas:842)
    /// against <paramref name="armorClass"/>, the decoded `defense` the
    /// caller read after condition 11. A natural 1 misses before any
    /// condition runs; 20 counts as 100; the attacker's condition 10 then
    /// the defender's condition 16 change the ShortInt gAttackRoll, and the
    /// swing hits when that is not negative and, with thac0Adj, reaches
    /// 60 - armor class. <paramref name="attackRoll"/> is the final
    /// gAttackRoll (1 on a natural 1).
    /// Condition 11's own gAttackRoll changes are not added: the source
    /// ran it before this roll replaced gAttackRoll (see
    /// <see cref="CombatEffectConditionService.ApplyDefenderArmorClassCondition"/>).
    /// Unimplemented: fxengine.pas:573-582 zone1's modPartyThac0 or
    /// modMonThac0 (the light-level cases never match); taken as 0.
    /// </summary>
    private bool AttackRoll(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int armorClass,
        out int attackRoll)
    {
        var roll = random.Next(1, 20);
        TriggerAttackRollDraws(attacker, defender, roll);
        if (roll == 1)
        {
            attackRoll = 1;
            return false;
        }

        attackRoll = unchecked((sbyte)
            CombatEffectConditionService
                .ApplyDefenderAttackRollCondition(
                    defender,
                    attacker.Character,
                    roll,
                    attackerModifier:
                        CombatEffectConditionService
                            .ApplyAttackerAttackRollCondition(
                                attacker.Character,
                                defender.Character,
                                CombatTargetOf(session, attacker))));
        return attackRoll >= 0 &&
            attackRoll + attacker.EffectiveThac0 >=
                60 - armorClass;
    }

    /// <summary>
    /// combatAddr^.target as a character, or null when the attacker has no
    /// target in this session.
    /// </summary>
    private static Character? CombatTargetOf(
        CombatSession session,
        CombatantState attacker) =>
        attacker.Target is { } id
            ? session.Combatants
                .FirstOrDefault(candidate =>
                    candidate.Character.Identity.Id == id)
                ?.Character
            : null;

    private static int EffectiveArmorClass(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind)
    {
        return IsFromBehind(attacker, defender, fromBehind)
            ? defender.GetRearArmorClass()
            : defender.FrontArmorClass;
    }

    private static bool IsFromBehind(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind) =>
        fromBehind ||
        defender.FlankCount > 1 &&
        defender.FlankSpread > 4 &&
        CombatPositionGeometry.DirectionToward(
            attacker.Position,
            defender.Position) == defender.Facing;

    private static void RemoveInvisibility(Character character)
    {
        while (character.RemoveEffect(
                   KnownEffectIds.Invisibility))
        {
        }
    }

    /// <summary>
    /// cbtacts.pas:900-913 MakeAttack. SetCreatureFacing also stores the
    /// facing (cbtmap.pas:426): the attacker faces the defender, and the
    /// defender faces the first creature to attack it and then stays so.
    /// PORT DEFECT: for a defender outside the view the source skips that
    /// call, so the defender keeps the opposite facing on the first attack
    /// and turns about on each later one; the port has no view here and
    /// treats every defender as visible.
    /// </summary>
    private static void TurnForAttack(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind)
    {
        attacker.Facing = CombatPositionGeometry.DirectionToward(
            attacker.Position,
            defender.Position);
        if (!fromBehind && defender.FlankCount < 2)
        {
            defender.Facing = CombatPositionGeometry.DirectionToward(
                defender.Position,
                attacker.Position);
        }
    }

    private static int EffectiveArmorClass(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind,
        bool backstab) =>
        backstab
            ? defender.GetRearArmorClass() - 4
            : EffectiveArmorClass(attacker, defender, fromBehind);

    private static bool IsBackstab(
        CombatantState attacker,
        CombatantState defender)
    {
        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        var thiefLevel = attacker.Character.Progression.ClassLevels[6];
        var weapon = attacker.PrimaryWeapon;
        return thiefLevel > 0 &&
            (weapon is null || weapon.BackstabCapable) &&
            defender.FlankCount > 1 &&
            IsAdjacent(attacker.Position, defender.Position) &&
            (defender.Character.Appearance.IconDimensions & 0x7f) <= 1 &&
            CombatPositionGeometry.DirectionToward(
                attacker.Position,
                defender.Position) == defender.Facing;
    }

    /// <summary>
    /// cbtacts.pas:274-276: phase 1 rolls curRolls/curDice/curMod[1], which
    /// WeaponAdjust (charhlp.pas:348-371) and the large-target swap
    /// (cbtacts.pas:807-815) fill from the readied weapon. Phase 2 rolls
    /// curRolls/curDice/curMod[2] (runtime index 1), which RecalcStats
    /// copies from the unarmed phase-2 profile (charhlp.pas:714-718) and
    /// no weapon changes.
    /// </summary>
    private (byte Dice, byte Sides, sbyte Modifier)
        ResolvePhaseDamageProfile(
            CombatantState attacker,
            int phase,
            CombatWeaponProfile? weapon,
            CombatAttackProfile fallback,
            CombatantState defender)
    {
        if (phase == 2)
        {
            var runtime = attacker.Character.Runtime;
            return (
                runtime.CurrentRolls[1],
                runtime.CurrentDice[1],
                runtime.CurrentModifiers[1]);
        }

        return ResolveDamageProfile(weapon, fallback, defender);
    }

    private (byte Dice, byte Sides, sbyte Modifier)
        ResolveDamageProfile(
            CombatWeaponProfile? weapon,
            CombatAttackProfile fallback,
            CombatantState defender)
    {
        if (weapon is null)
        {
            return (
                fallback.DamageDice,
                fallback.DamageSides,
                fallback.DamageModifier);
        }

        if (IsLargeTarget(defender) &&
            weapon.LargeDamageDice > 0)
        {
            return (
                weapon.LargeDamageDice,
                weapon.LargeDamageSides,
                checked((sbyte)(
                    fallback.DamageModifier -
                    weapon.DamageModifier +
                    weapon.LargeDamageModifier)));
        }

        return (
            weapon.DamageDice,
            weapon.DamageSides,
            weapon.DamageModifier);
    }

    private static bool IsLargeTarget(CombatantState defender)
    {
        var dimensions =
            defender.Character.Appearance.IconDimensions;
        return dimensions > 0x80 ||
            (dimensions & 0x7f & 0x07) > 1;
    }

    private static int BackstabMultiplier(CombatantState attacker) =>
        (Math.Max(1, (int)attacker.Character.Progression.ClassLevels[6]) - 1) / 4 + 2;

    public bool TryParalyzeTarget(
        Character defender,
        ushort minutes,
        Character? attacker = null)
    {
        // effhndlr.pas:691-698 ParalyzeTarget only rolls a type-0 save and
        // then AddEffect(52): it never reads effect 97 and never runs
        // condition 9. Effect 99 protects through that save, which
        // condition 12 sets to 100 (effhndlr.pas:1946-1951).
        ArgumentNullException.ThrowIfNull(defender);
        if (new SavingThrowService(random, moon).Roll(
            defender,
            0,
            0,
            attacker).Saved)
        {
            return false;
        }

        defender.AddEffect(new(
            KnownEffectIds.Paralyzed,
            minutes,
            12,
            0));
        return true;
    }

    public bool TryParalyzeTarget(
        CombatantState defender,
        ushort minutes,
        Character? attacker = null)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (!TryParalyzeTarget(defender.Character, minutes, attacker))
        {
            return false;
        }

        defender.EndActions();
        return true;
    }

    /// <summary>
    /// effhndlr.pas:1637-1643 EffDragonSlayer, from the attacker's
    /// condition 10 (fxengine.pas:419-421, last) and condition 4 (line 388,
    /// after effects 7 and 29). Against a target with targetFlags bit $01
    /// it rolls RollDice(1, 12) * 3 + 4 + the Strength damage adjustment
    /// (RollDice, so diceCount is untouched) and adds 2 to gAttackRoll.
    /// The target is the wielder's, which MakeAttack sets to the defender
    /// (cbtacts.pas:913). Returns null, drawing nothing, otherwise. The
    /// effectScratch.other it writes is rewritten before every read.
    /// The condition-10 +2 is <see cref="EffectModifierService.GetModifier"/>'s
    /// attack-roll modifier; the condition-4 +2 lands after the hit test,
    /// and nothing reads gAttackRoll again before the next roll
    /// (fxengine.pas:552, 568), so the port omits it.
    /// </summary>
    private int? DragonSlayerReplacement(
        Character attacker,
        Character defender)
    {
        if (!attacker.HasEffect(KnownEffectIds.DragonSlayer) ||
            (defender.Runtime.TargetFlags & 0x01) == 0)
        {
            return null;
        }

        var dice = random.Next(1, 12);
        return checked(dice * 3 + 4 +
            CharacterCombatAdjustments.StrengthDamage(attacker));
    }

    /// <summary>
    /// fxengine.pas:569-571 AttackRoll: the attacker's condition 10 runs
    /// only when the d20 is above 1, before the defender's condition 16.
    /// Of its handlers (fxengine.pas:419-421) only effect 7, first, and
    /// effect 75, last, draw dice; the damage each sets in currentDamage
    /// is overwritten by CalcWeaponDamage (cbtacts.pas:274). Their
    /// attack-roll changes are read-time modifiers
    /// (<see cref="CombatEffectConditionService.ApplyAttackerAttackRollCondition"/>
    /// and the stored thac0Adj).
    /// </summary>
    private void TriggerAttackRollDraws(
        CombatantState attacker,
        CombatantState defender,
        int roll)
    {
        if (roll > 1)
        {
            _ = TriggerSetAttackDamage(attacker, defender);
            _ = DragonSlayerReplacement(attacker.Character, defender.Character);
        }
    }

    /// <summary>
    /// effhndlr.pas:784-806 EffSetAttackDamage, run from the attacker's
    /// condition 10 (fxengine.pas:419) and condition 4 (line 388). It reads
    /// the wielder's target, which MakeAttack sets to the defender
    /// (cbtacts.pas:913). Within two cells (CalcDistance &lt; 2) it rolls
    /// 1d6 + Strength damage + 2 + the readied weapon's plus and sets
    /// thac0Adj to thac0Base + the Strength to-hit adjustment; farther it
    /// rolls 1d4 + 1 + the plus and uses the Dexterity missile adjustment.
    /// thac0Adj stays set after the attack, dropping the weapon's magic
    /// and racial bonuses until the next recalculation (charhlp.pas:
    /// 340-369, 718-729). Both conditions draw the die; only condition 4
    /// keeps the damage, as currentDamage, which the source stores as a
    /// Byte (the replacement wraps in ModifyWeaponDamage). Returns null
    /// without the effect.
    /// PORT DEFECT: CalcDistance (charhlp.pas:1421-1436) halves the target
    /// list's distance from the attacker's footprint, ignoring terrain;
    /// the port measures cell to cell, which matches only for one-cell
    /// icons.
    /// PORT DEFECT: RollDamageDice also leaves GDVars.diceCount at 1
    /// (fxengine.pas:633) for a later EffRingFireRes (effhndlr.pas:1386);
    /// the port passes each damage roll's dice count explicitly.
    /// </summary>
    private int? TriggerSetAttackDamage(
        CombatantState attacker,
        CombatantState target)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.SetAttackDamage))
        {
            return null;
        }

        // effhndlr.pas:791-792: itemPlus is a Byte read from equipped[0],
        // so a cursed -1 reads as 255; the Byte currentDamage wraps it
        // back.
        // SOURCE DEFECT (effhndlr.pas:787-792): with no readied weapon the
        // local itemPlus is never set and holds whatever the stack held.
        // C# has no uninitialized locals, so the port reads 0.
        var itemPlus = unchecked((byte)(attacker.PrimaryWeapon?.Plus ?? 0));
        var melee = CombatPositionGeometry.ChebyshevDistance(
            attacker.Position,
            target.Position) < 2;
        var character = attacker.Character;
        character.Runtime.AdjustedThac0 = unchecked((byte)(
            character.Progression.BaseThac0 +
            (melee
                ? CharacterCombatAdjustments.StrengthToHit(character)
                : CharacterCombatAdjustments.DexterityMissile(character))));
        return effects.GetSetAttackDamageReplacement(
            character,
            melee,
            melee ? Roll(1, 6) : 0,
            melee ? 0 : Roll(1, 4),
            itemPlus);
    }

    private int Roll(byte count, byte sides)
    {
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            // fxengine.pas:627: Random(b) + 1. Turbo Pascal's Random(0)
            // still draws and returns 0, so a zero-sided die is 1; only a
            // phase-2 profile can have one.
            total = checked(total + random.Next(1, Math.Max((int)sides, 1)));
        }

        return total;
    }

    /// <summary>
    /// effhndlr.pas:2086-2093 EffDisruption's leveled-undead branch. It is
    /// the last attacker condition-4 effect (fxengine.pas:387-391), so it
    /// sees the finished <paramref name="damage"/>; the level-zero
    /// doubling is in <see cref="EffectModifierService.ModifyWeaponDamage"/>.
    /// The source reads the wielder's target, which MakeAttack has just
    /// set to the defender (cbtacts.pas:913), so the defender is tested.
    /// KillCreature (fxengine.pas:245-262) sets it Gone with "is
    /// disrupted". CalcWeaponDamage then still runs the out-of-play
    /// defender's condition-5 effects on currentDamage (cbtacts.pas:280),
    /// with their messages, image loss and Zap Attacker; RollAttacks skips
    /// ProcessAttackResult for it (line 840), so the damage they leave,
    /// and the backstab multiplier (lines 281-285), go unused.
    /// </summary>
    private bool TryDisrupt(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        List<CombatEvent> events,
        sbyte? damagingItemPlus,
        out bool missileAvoided)
    {
        missileAvoided = false;
        if (!attacker.Character.HasEffect(KnownEffectIds.Disruption) ||
            (defender.Character.Identity.CharacterType & 0x02) == 0 ||
            defender.Character.Runtime.LevelUndead == 0)
        {
            return false;
        }

        session.KillCreature(
            defender,
            CreatureStatus.Gone,
            "is disrupted",
            attacker);
        events.AddRange(session.TakeEvents());
        missileAvoided = new CombatDefenderDamageEffectService(random)
            .Apply(
                session,
                attacker,
                defender,
                damage,
                events,
                damagingItemPlus)
            .MissileAvoided;
        return true;
    }

    private (
        int Applied,
        IReadOnlyList<EffectId> EffectsRemoved,
        SpellId? SpellInterrupted,
        bool TargetParalyzed,
        ItemId? DisarmedItemId,
        bool MissileAvoided) ApplyDamage(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        CombatAttackManner manner,
        List<CombatEvent> events,
        sbyte? damagingItemPlus = null,
        int backstabMultiplier = 1)
    {
        if (defender.Character.Status == CreatureStatus.Dead &&
            !defender.Character.InPlay)
        {
            damage = 0;
        }
        // cbtacts.pas:280 CalcWeaponDamage: the defender's condition-5
        // effects follow the hit sound and precede ProcessAttackResult.
        var defended =
            new CombatDefenderDamageEffectService(random)
                .Apply(
                    session,
                    attacker,
                    defender,
                    damage,
                    events,
                    damagingItemPlus);
        damage = defended.Damage;
        if (backstabMultiplier != 1)
        {
            // cbtacts.pas:281-285: the backstab multiplier applies after
            // the defender's condition-5 effects.
            // SOURCE DEFECT: currentDamage is a Byte, so the product wraps.
            damage = unchecked((byte)(damage * backstabMultiplier));
        }
        var outcome = ProcessAttackResult(
            session,
            attacker,
            defender,
            manner,
            damage,
            shownDamage: null,
            weaponModifiers: true,
            events);
        var targetParalyzed = false;
        if (outcome.Damage.Applied > 0 && defender.IsInPlay)
        {
            targetParalyzed =
                new CombatPostHitEffectService(random, session.RobeMoon).Apply(
                    session,
                    attacker,
                    defender,
                    attacker.AttackPhase == 2
                        ? (byte)3
                        : (byte)2);
        }
        return (
            outcome.Damage.Applied,
            outcome.Damage.EffectsRemoved,
            outcome.Damage.SpellInterrupted,
            targetParalyzed,
            outcome.Condition?.DisarmedItemId,
            defended.MissileAvoided);
    }

    /// <summary>
    /// cbtacts.pas:299-362 ProcessAttackResult for a hit: InflictDamage,
    /// the attack line with the shown damage, "lost a spell" for a
    /// casting defender, then for a defender out of play "goes down" and
    /// its status line, the hit-point-zero removals and condition 13, and
    /// CreatureDowned while still out of play and not Exploded.
    /// </summary>
    private static (
        CombatDamageResult Damage,
        CombatEffectConditionResult? Condition) ProcessAttackResult(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackManner manner,
        int damage,
        byte? shownDamage,
        bool weaponModifiers,
        List<CombatEvent> events)
    {
        var result = CombatDamageService.Apply(
            defender,
            damage,
            weaponModifiers ? attacker.Character : null,
            null,
            weaponModifiers ? attacker.PrimaryWeapon : null);
        // SOURCE DEFECT: shownDamage is a Byte parameter; larger damage
        // prints wrapped.
        events.Add(new CombatAttackEvent(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id,
            manner,
            Hit: true,
            shownDamage ?? unchecked((byte)result.ModifiedDamage),
            // cbtacts.pas:334: the status after InflictDamage, which never
            // sets Gone itself, so only an earlier Gone remains.
            DefenderGone: defender.Character.Status == CreatureStatus.Gone));
        if (result.SpellInterrupted is not null)
        {
            events.Add(new CombatSpellLostEvent(
                defender.Character.Identity.Id));
        }
        if (defender.IsInPlay)
        {
            return (result, null);
        }
        events.Add(new CombatGoesDownEvent(
            defender.Character.Identity.Id,
            defender.Character.Status));
        // Lines 356-360: condition 13 and CreatureDowned, with any downs
        // the condition's effects cause first.
        var condition = session.ResolveHitPointZeroEffects(
            defender,
            attacker);
        events.AddRange(session.TakeEvents());
        return (result, condition);
    }

    private static bool IsAdjacent(CombatPosition first, CombatPosition second) =>
        Math.Max(
            Math.Abs(first.X - second.X),
            Math.Abs(first.Y - second.Y)) == 1;
}
