using ModernGoldBox.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// What the shared <see cref="AttackRules{TCreature}"/> ask of CoK for one MakeAttack call: the weapon profile, the effects (run by
/// the session's <see cref="ChampionsEffectEngine"/>), and the events and totals the screens show.
/// </summary>
/// <param name="profile">The first form's dice, or null for the attacker's own current profile.</param>
internal sealed class CombatAttackHost(
    CombatSession session,
    IRandom random,
    CombatAttackProfile? profile = null) : IAttackHost<CombatantState>
{
    private const int ArmorClassOffset = 60;
    private const int Thief = (int)CharacterClass.Thief;

    private readonly List<EffectId> effectsRemoved = [];
    private byte frontDefense;
    private byte rearDefense;
    private int weaponDamage;
    private bool avoided;
    private int hits;
    private int missilesAvoided;
    private int damageRolled;
    private int damageApplied;
    private SpellId? spellInterrupted;
    private ItemId? disarmedItemId;
    private bool targetParalyzed;

    /// <summary>The attack's observable steps, in source order.</summary>
    public List<CombatEvent> Events { get; } = [];

    /// <summary>GDVars.gAttackRoll, where the effects change it.</summary>
    public int AttackRoll
    {
        get => session.EffectAttackRoll;
        set => session.EffectAttackRoll = value;
    }

    // DECIDED (user, 2026-12-25): damage below 0 is 0, in both games. The source's currentDamage is a Byte (gdvars.pas:396), so dice
    // plus a negative modifier below 0 wrap to about 250 before its ineffective test against 0 (cbtacts.pas:274-278).
    // SOURCE DEFECT: a backstab's product past 255 wraps (line 282).
    public int Damage
    {
        get => session.EffectState.CurrentDamage;
        set => session.EffectState.CurrentDamage = unchecked((byte)Math.Max(0, value));
    }

    public bool IsHelpless(CombatantState creature) => CombatActionPolicy.IsHelpless(creature);

    public int Distance(CombatantState from, CombatantState to) => session.Distance(from, to);

    public byte? ReadiedRange(CombatantState creature) => creature.PrimaryWeapon?.Range;

    // DECIDED (user, 2026-12-23; CB-7): the source also counts earlier class levels (cbtacts.pas:1333-1334); no CoK code sets them,
    // so only the plain class level counts.
    public int BackstabLevel(CombatantState attacker) =>
        attacker.PrimaryWeapon is null or { BackstabCapable: true }
            ? Math.Max(0, (int)attacker.Character.Progression.ClassLevels[Thief])
            : 0;

    /// <summary>
    /// cbtacts.pas:816-817, magic.pas:858-859: the defender's statistics are worked out again, then its condition 11 effects change the
    /// stored armor class. The large-target dice are chosen in <see cref="Dice"/>.
    /// </summary>
    // SOURCE DEFECT (cbtacts.pas:817, magic.pas:859, fxengine.pas:568): what condition 11 does to gAttackRoll (Blind, protection from
    // evil and good) is lost, because each attack roll starts afresh. Kept.
    // PORT DEFECT: a session without an item catalog cannot work the statistics out again, so there the change is undone once the
    // armor class has been read; otherwise each attack would add to it.
    public void PrepareAttack(CombatantState attacker, CombatantState defender)
    {
        var runtime = defender.Character.Runtime;
        defender.RecalculateStats();
        var (front, rear) = (runtime.FrontArmorClass, runtime.RearArmorClass);
        Trigger(EffectCondition.DefenderArmorClass, defender, attacker);
        frontDefense = unchecked((byte)(ArmorClassOffset - defender.FrontArmorClass));
        rearDefense = unchecked((byte)(ArmorClassOffset - defender.RearArmorClass));
        if (defender.StatsRecalculation is null)
        {
            (runtime.FrontArmorClass, runtime.RearArmorClass) = (front, rear);
        }
    }

    public byte FrontDefense(CombatantState defender) => frontDefense;

    public byte RearDefense(CombatantState defender) => rearDefense;

    public void RemoveInvisibility(CombatantState creature)
    {
        while (creature.Character.RemoveEffect(KnownEffectIds.Invisibility))
        {
        }
    }

    /// <summary>
    /// fxengine.pas:571-572. The damage effects 7 and 75 set here is overwritten by CalcWeaponDamage (cbtacts.pas:274).
    /// </summary>
    public void ApplyAttackRollEffects(CombatantState attacker, CombatantState defender)
    {
        Trigger(EffectCondition.AttackRollAttacker, attacker, attacker);
        Trigger(EffectCondition.AttackRollDefender, defender, attacker);
        // gAttackRoll is a ShortInt.
        AttackRoll = unchecked((sbyte)AttackRoll);
    }

    public int AttackBonus(CombatantState attacker) =>
        attacker.EffectiveThac0 +
        (attacker.Side == CombatSide.Player ? session.ZoneThac0.Party : session.ZoneThac0.Monsters);

    /// <summary>
    /// cbtacts.pas:274-276. The first form rolls the readied weapon, with its large-target dice against a large defender
    /// (lines 807-815); the second rolls the creature's own second profile, which no weapon changes (charhlp.pas:714-718).
    /// </summary>
    public AttackDice Dice(CombatantState attacker, CombatantState defender, int form)
    {
        var runtime = attacker.Character.Runtime;
        if (form == 2)
        {
            return new(runtime.CurrentRolls[1], runtime.CurrentDice[1], runtime.CurrentModifiers[1]);
        }

        if (attacker.PrimaryWeapon is not { } weapon)
        {
            return profile is null
                ? new(runtime.CurrentRolls[0], runtime.CurrentDice[0], runtime.CurrentModifiers[0])
                : new(profile.DamageDice, profile.DamageSides, profile.DamageModifier);
        }

        return IsLarge(defender) && weapon.LargeDamageDice > 0
            ? new(
                weapon.LargeDamageDice,
                weapon.LargeDamageSides,
                unchecked((sbyte)((profile?.DamageModifier ?? weapon.DamageModifier) - weapon.DamageModifier + weapon.LargeDamageModifier)))
            : new(weapon.DamageDice, weapon.DamageSides, weapon.DamageModifier);
    }

    public void HitLanded(CombatantState attacker, CombatantState defender) =>
        Events.Add(new CombatSoundEvent(CombatSoundCue.Hit));

    /// <summary>cbtacts.pas:279-280.</summary>
    public void ApplyDamageEffects(CombatantState attacker, CombatantState defender)
    {
        Trigger(EffectCondition.WeaponDamageAttacker, attacker, attacker);
        weaponDamage = Damage;
        ApplyDefenderEffects(attacker, defender);
    }

    /// <summary>A given damage in place of the weapon's roll and the attacker's condition 4.</summary>
    public void SetFixedDamage(CombatantState attacker, CombatantState defender, int fixedDamage)
    {
        Damage = fixedDamage;
        weaponDamage = Damage;
        ApplyDefenderEffects(attacker, defender);
    }

    /// <summary>cbtacts.pas:280: the defender's condition 5 on <see cref="Damage"/>.</summary>
    private void ApplyDefenderEffects(CombatantState attacker, CombatantState defender)
    {
        // effhndlr.pas:1213-1214 AvoidMissile: gAttackRoll := -1 and Dec(hitsMade[1]). The swing still prints its 0-point hit. No other
        // condition 5 effect touches the roll, so it tells whether that happened.
        var roll = AttackRoll;
        AttackRoll = 0;
        Trigger(EffectCondition.WeaponDamageDefender, defender, attacker);
        avoided = AttackRoll < 0;
        if (avoided)
        {
            missilesAvoided++;
        }
        else
        {
            AttackRoll = roll;
        }
    }

    /// <summary>
    /// cbtacts.pas:299-362: InflictDamage, the attack line, "lost a spell" for a casting defender, then for one out of play
    /// "goes down" and its status line, the hit-point-zero removals and condition 13, and CreatureDowned while it is still
    /// out of play and not Exploded.
    /// </summary>
    public void ProcessResult(
        CombatantState attacker, CombatantState defender, AttackManner manner, byte damage, byte shownDamage, bool hit)
    {
        if (!hit)
        {
            Events.Add(new CombatSoundEvent(CombatSoundCue.Miss));
            AddAttackLine(attacker, defender, manner, false, 0);
            return;
        }

        var slain = manner == AttackManner.SlayHelpless;
        var result = CombatDamageService.Apply(
            defender,
            damage,
            slain ? null : attacker.Character,
            null,
            slain ? null : attacker.PrimaryWeapon);
        if (!avoided)
        {
            hits++;
        }
        // The rolled damage is reported with the backstab's multiplier, before the defender's effects.
        damageRolled += slain
            ? damage
            : unchecked((byte)(weaponDamage * (manner == AttackManner.Backstab
                ? AttackRules<CombatantState>.BackstabMultiplier(BackstabLevel(attacker))
                : 1)));
        damageApplied += result.Applied;
        effectsRemoved.AddRange(result.EffectsRemoved);
        spellInterrupted ??= result.SpellInterrupted;
        if (!slain)
        {
            Damage = result.ModifiedDamage;
        }

        AddAttackLine(attacker, defender, manner, true, slain ? shownDamage : unchecked((byte)result.ModifiedDamage));
        if (result.SpellInterrupted is not null)
        {
            Events.Add(new CombatSpellLostEvent(defender.Character.Identity.Id));
        }
        if (defender.IsInPlay)
        {
            return;
        }

        Events.Add(new CombatGoesDownEvent(defender.Character.Identity.Id, defender.Character.Status));
        // Lines 356-360: condition 13 and CreatureDowned, with any downs the condition's effects cause first.
        disarmedItemId = session.ResolveHitPointZeroEffects(defender, attacker)?.DisarmedItemId ?? disarmedItemId;
        Events.AddRange(session.TakeEvents());
    }

    public void TriggerHitEffects(CombatantState attacker, CombatantState defender, int form)
    {
        var held = CountHeld(defender);
        Trigger(form + 1, attacker, attacker);
        targetParalyzed |= CountHeld(defender) > held;
    }

    private static int CountHeld(CombatantState creature) =>
        creature.Character.Effects.Count(effect => effect.Id == KnownEffectIds.Paralyzed);

    public void EndActions(CombatantState creature) => creature.EndActions();

    public CombatAttackResult ToResult(AttackSummary outcome, CombatantState defender) =>
        new(
            hits > 0,
            AttackRoll,
            damageRolled,
            damageApplied,
            defender.Character.Status,
            defender.DyingTurns,
            outcome.PrimaryAttacks + outcome.SecondaryAttacks,
            hits,
            outcome.Manner == AttackManner.Backstab,
            effectsRemoved,
            spellInterrupted,
            disarmedItemId is not null,
            disarmedItemId,
            targetParalyzed,
            missilesAvoided)
        {
            PhaseOneAttacksAttempted = outcome.PrimaryAttacks,
            Events = Events,
        };

    // cbtacts.pas:334 checks the status after InflictDamage, which never sets Gone itself, so only an earlier Gone remains.
    private void AddAttackLine(CombatantState attacker, CombatantState defender, AttackManner manner, bool hit, byte shownDamage) =>
        Events.Add(new CombatAttackEvent(
            attacker.Character.Identity.Id,
            defender.Character.Identity.Id,
            (CombatAttackManner)manner,
            hit,
            shownDamage,
            DefenderGone: defender.Character.Status == CreatureStatus.Gone));

    private static bool IsLarge(CombatantState defender)
    {
        var dimensions = defender.Character.Appearance.IconDimensions;
        return dimensions > 0x80 || (dimensions & 0x07) > 1;
    }

    /// <summary>
    /// fxengine.pas TriggerEffectsWithCondition while the attacker is GDVars.curChar (cbtacts.pas:922-923); what the effects print
    /// joins the attack's own events in order.
    /// </summary>
    private void Trigger(int condition, CombatantState creature, CombatantState attacker)
    {
        var state = session.EffectState;
        var previous = state.CurrentCreature;
        state.CurrentCreature = attacker;
        session.EffectsFor(random).Trigger(condition, creature);
        state.CurrentCreature = previous;
        Events.AddRange(session.TakeEvents());
    }
}
