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
/// What the shared <see cref="AttackRules{TCreature}"/> ask of CoK for one MakeAttack call: the weapon profile, the effect
/// services, and the events and totals the screens show.
/// </summary>
/// <param name="profile">The first form's dice, or null for the attacker's own current profile.</param>
/// <param name="damagingItemPlus">The plus of the fired or thrown item; null means the readied weapon.</param>
internal sealed class CombatAttackHost(
    CombatSession session,
    IRandom random,
    CombatAttackProfile? profile = null,
    sbyte? damagingItemPlus = null) : IAttackHost<CombatantState>
{
    private const int ArmorClassOffset = 60;
    private const int Thief = (int)CharacterClass.Thief;

    private readonly EffectModifierService effects = new();
    private readonly List<EffectId> effectsRemoved = [];
    private byte damage;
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

    public int AttackRoll { get; set; }

    // DECIDED (user, 2026-12-25): damage below 0 is 0, in both games. The source's currentDamage is a Byte (gdvars.pas:396), so dice
    // plus a negative modifier below 0 wrap to about 250 before its ineffective test against 0 (cbtacts.pas:274-278).
    // SOURCE DEFECT: a backstab's product past 255 wraps (line 282).
    public int Damage
    {
        get => damage;
        set => damage = unchecked((byte)Math.Max(0, value));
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

    // The large-target dice are chosen in Dice.
    public void PrepareAttack(CombatantState attacker, CombatantState defender) =>
        CombatEffectLifecycleService.PrepareDefenderArmorClass(defender);

    public byte FrontDefense(CombatantState defender) => unchecked((byte)(ArmorClassOffset - defender.FrontArmorClass));

    public byte RearDefense(CombatantState defender) => unchecked((byte)(ArmorClassOffset - defender.GetRearArmorClass()));

    public void RemoveInvisibility(CombatantState creature)
    {
        while (creature.Character.RemoveEffect(KnownEffectIds.Invisibility))
        {
        }
    }

    /// <summary>
    /// fxengine.pas:571-572. Of the attacker's condition 10 handlers (lines 419-421) only effect 7, first, and effect 75, last,
    /// draw dice; the damage they set here is overwritten by CalcWeaponDamage (cbtacts.pas:274). Condition 11's own
    /// gAttackRoll changes are not added: the source ran it before this roll replaced gAttackRoll (see
    /// <see cref="CombatEffectConditionService.ApplyDefenderArmorClassCondition"/>).
    /// </summary>
    public void ApplyAttackRollEffects(CombatantState attacker, CombatantState defender)
    {
        _ = TriggerSetAttackDamage(attacker, defender);
        _ = DragonSlayerReplacement(attacker.Character, defender.Character);
        // gAttackRoll is a ShortInt.
        AttackRoll = unchecked((sbyte)CombatEffectConditionService.ApplyDefenderAttackRollCondition(
            defender,
            attacker.Character,
            AttackRoll,
            CombatEffectConditionService.ApplyAttackerAttackRollCondition(
                attacker.Character,
                defender.Character,
                (attacker.Target as CombatantState)?.Character)));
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

    /// <summary>cbtacts.pas:279-280. Effect 7's die is drawn before effect 75's (fxengine.pas:388).</summary>
    public void ApplyDamageEffects(CombatantState attacker, CombatantState defender)
    {
        var setAttackReplacement = TriggerSetAttackDamage(attacker, defender);
        Damage = CombatEffectConditionService.ApplyWeaponDamageCondition(
            attacker.Character,
            Damage,
            defender.Character,
            DragonSlayerReplacement(attacker.Character, defender.Character),
            setAttackReplacement);
        weaponDamage = Damage;
        Disrupt(attacker, defender);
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
    public void ApplyDefenderEffects(CombatantState attacker, CombatantState defender)
    {
        var defended = new CombatDefenderDamageEffectService(random).Apply(
            session,
            attacker,
            defender,
            Damage,
            Events,
            damagingItemPlus);
        Damage = defended.Damage;
        avoided = defended.MissileAvoided;
        if (avoided)
        {
            // effhndlr.pas:1213-1214 AvoidMissile: gAttackRoll := -1 and Dec(hitsMade[1]). The swing still prints its 0-point hit.
            missilesAvoided++;
            AttackRoll = -1;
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

    public void TriggerHitEffects(CombatantState attacker, CombatantState defender, int form) =>
        targetParalyzed |= new CombatPostHitEffectService(random, session.RobeMoon).Apply(
            session,
            attacker,
            defender,
            (byte)(form + 1));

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
    /// effhndlr.pas:2086-2093 EffDisruption's leveled-undead branch, the last of the attacker's condition 4 effects
    /// (fxengine.pas:387-391); the level-zero doubling is in <see cref="EffectModifierService.ModifyWeaponDamage"/>. KillCreature
    /// (fxengine.pas:245-262) sets the defender Gone with "is disrupted". Its condition 5 effects still run afterwards
    /// (cbtacts.pas:280), and RollAttacks skips ProcessAttackResult for it (line 840).
    /// </summary>
    private void Disrupt(CombatantState attacker, CombatantState defender)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.Disruption) ||
            (defender.Character.Identity.CharacterType & 0x02) == 0 ||
            defender.Character.Runtime.LevelUndead == 0)
        {
            return;
        }

        session.KillCreature(defender, CreatureStatus.Gone, "is disrupted", attacker);
        Events.AddRange(session.TakeEvents());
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
        var melee = session.Distance(attacker, target) < 2;
        var character = attacker.Character;
        character.Runtime.AdjustedThac0 = unchecked((byte)(
            character.Progression.BaseThac0 +
            (melee
                ? CharacterCombatAdjustments.StrengthToHit(character)
                : CharacterCombatAdjustments.DexterityMissile(character))));
        return effects.GetSetAttackDamageReplacement(
            character,
            melee,
            melee ? random.Next(1, 6) : 0,
            melee ? 0 : random.Next(1, 4),
            itemPlus);
    }
}
