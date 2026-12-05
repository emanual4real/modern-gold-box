using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAttackCommand
{
    private readonly EffectModifierService effects = new();
    private readonly IRandom random;
    internal IRandom Random => random;

    public CombatAttackCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        return ExecuteSingle(session, attacker, defender, damage, consumeActions: true);
    }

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
        var roll = random.Next(1, 20);
        roll = CombatEffectConditionService
            .ApplyDefenderAttackRollCondition(
                defender,
                attacker.Character,
                roll);
        return RollHits(
            roll,
            attacker,
            defender,
            EffectiveArmorClass(
                attacker,
                defender,
                fromBehind: false),
            CombatEffectConditionService
                .ApplyAttackerAttackRollCondition(
                    attacker.Character,
                    defender.Character) +
            CombatEffectConditionService
                .ApplyDefenderArmorClassCondition(
                    defender.Character,
                    attacker.Character));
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
        adjustedRoll += effects.GetModifier(
            defender.Character,
            EffectModifierKind.AttackRoll);
        return adjustedRoll >= 0 &&
            adjustedRoll + sixtyMinusThac0 >
            defender.FrontArmorClass;
    }

    public CombatAttackResult ExecuteEquipped(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        var weapon = attacker.PrimaryWeapon ??
            throw new InvalidOperationException("The combatant has no configured primary weapon.");
        return Execute(
            session,
            attacker,
            defender,
            weapon.ToAttackProfile(attacker.GetAttacksRemaining(1)));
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
            session.GetAdjacentEnemyTargets(
                attacker.Character.Identity.Id));
        if (targets.Count == 0)
        {
            return null;
        }

        var attacks = new List<(CombatantState Target, CombatAttackResult Result)>(
            targets.Count);
        foreach (var target in targets)
        {
            attacker.AttackPhase = 1;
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
        }

        attacker.EndActions();
        return new(attacks);
    }

    public CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind = false)
    {
        return ExecuteInternal(
            session,
            attacker,
            defender,
            profile,
            fromBehind,
            armorClassPenalty: 0);
    }

    internal CombatAttackResult ExecuteRanged(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        int armorClassPenalty) =>
        ExecuteInternal(
            session,
            attacker,
            defender,
            profile,
            fromBehind: false,
            armorClassPenalty);

    private CombatAttackResult ExecuteInternal(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        CombatAttackProfile profile,
        bool fromBehind,
        int armorClassPenalty,
        bool endActionsWhenSpent = true)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.Validate();
        ValidateAttack(session, attacker, defender, melee: false);
        while (attacker.AttackPhase > 1 &&
            attacker.GetAttacksRemaining(attacker.AttackPhase) == 0)
        {
            attacker.AttackPhase--;
        }

        var profileForPhase = profile.WithAttacks(
            Math.Min(
                profile.Attacks,
                attacker.GetAttacksRemaining(attacker.AttackPhase)));
        if (profileForPhase.Attacks == 0)
        {
            throw new InvalidOperationException("The current attack phase has no attacks remaining.");
        }

        var attacks = 0;
        var hits = 0;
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
        if (!fromBehind)
        {
            defender.Facing = defender.FlankCount < 2
                ? CombatGeometry.Opposite(CombatGeometry.DirectionToward(
                    defender.Position,
                    attacker.Position))
                : CombatGeometry.Opposite(defender.Facing);
        }

        attacker.Target = defender.Character.Identity.Id;
        attacker.MadeAttack = true;
        var backstab = IsBackstab(attacker, defender);
        for (var attack = 0; attack < profileForPhase.Attacks && defender.IsInPlay; attack++)
        {
            if (!attacker.ConsumeAttack(attacker.AttackPhase))
            {
                break;
            }

            RemoveInvisibility(attacker.Character);
            lastAttackRoll = random.Next(1, 20);
            lastAttackRoll =
                CombatEffectConditionService
                    .ApplyDefenderAttackRollCondition(
                        defender,
                        attacker.Character,
                        lastAttackRoll);
            attacks++;
            if (!RollHits(
                lastAttackRoll,
                attacker,
                defender,
                checked(EffectiveArmorClass(attacker, defender, fromBehind, backstab) +
                    armorClassPenalty),
                CombatEffectConditionService
                    .ApplyAttackerAttackRollCondition(
                        attacker.Character,
                        defender.Character) +
                    CombatEffectConditionService
                        .ApplyDefenderArmorClassCondition(
                            defender.Character,
                            attacker.Character)))
            {
                continue;
            }

            var damageProfile = ResolveDamageProfile(
                attacker.PrimaryWeapon,
                profile,
                defender);
            if (TryMirrorImage(defender))
            {
                continue;
            }
            // SOURCE DEFECT: currentDamage is a Pascal Byte. A negative
            // expression wraps before the source's ineffective < 0 test.
            var damage = unchecked((byte)(
                CombatEffectConditionService.ApplyWeaponDamageCondition(
                    attacker.Character,
                    unchecked((byte)(
                        Roll(
                            damageProfile.Dice,
                            damageProfile.Sides) +
                        damageProfile.Modifier +
                        effects.GetModifier(
                            attacker.Character,
                            EffectModifierKind.WeaponDamage))),
                    defender.Character,
                    DragonSlayerReplacement(attacker.Character, defender.Character),
                    SetAttackDamageReplacement(
                        attacker,
                        defender,
                        damageProfile.Modifier))));
            if (backstab)
            {
                damage = unchecked((byte)(
                    damage * BackstabMultiplier(attacker)));
            }

            if (attacker.Character.HasEffect(KnownEffectIds.Disruption) &&
                (defender.Character.Identity.CharacterType & 0x02) != 0 &&
                defender.Character.Runtime.LevelUndead > 0)
            {
                defender.Character.Status = CreatureStatus.Gone;
                defender.Character.InPlay = false;
                defender.Character.CurrentHitPoints = 0;
                defender.Character.RemoveHitPointZeroEffects(effect =>
                    CombatEffectLifecycleService.ApplyRemoval(
                        defender,
                        effect));
                defender.EndActions();
                continue;
            }

            hits++;
            damageRolled += damage;
            var damageResult = ApplyDamage(
                session,
                attacker,
                defender,
                damage);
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
        }

        if (endActionsWhenSpent &&
            attacker.GetAttacksRemaining(1) == 0 &&
            attacker.GetAttacksRemaining(2) == 0)
        {
            attacker.Initiative = 0;
            attacker.Movement = 0;
            attacker.QueuedSpell = null;
            attacker.QueuedSpellSource = null;
        }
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
            TargetParalyzed: targetParalyzed);
    }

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
        RemoveInvisibility(attacker.Character);
        var roll = random.Next(1, 20);
        roll = CombatEffectConditionService
            .ApplyDefenderAttackRollCondition(
                defender,
                attacker.Character,
                roll);
        var hit = RollHits(
            roll,
            attacker,
            defender,
            EffectiveArmorClass(attacker, defender, fromBehind: false),
            CombatEffectConditionService
                .ApplyAttackerAttackRollCondition(
                    attacker.Character,
                    defender.Character) +
            CombatEffectConditionService
                .ApplyDefenderArmorClassCondition(
                    defender.Character,
                    attacker.Character));
        if (consumeActions)
        {
            attacker.Initiative = 0;
            attacker.Movement = 0;
            attacker.QueuedSpell = null;
            attacker.QueuedSpellSource = null;
        }

        if (!hit)
        {
            return new(
                false,
                roll,
                damage,
                0,
                defender.Character.Status,
                defender.Overkill,
                Hits: 0);
        }

        var damageResult = ApplyDamage(
            session,
            attacker,
            defender,
            damage);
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
            TargetParalyzed: damageResult.TargetParalyzed);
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

    private CombatAttackResult ExecuteFreeAttack(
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
        var backstab = IsBackstab(attacker, defender);
        var attacksAttempted = 0;
        var hits = 0;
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
                lastAttackRoll = random.Next(1, 20);
                lastAttackRoll =
                    CombatEffectConditionService
                        .ApplyDefenderAttackRollCondition(
                            defender,
                            attacker.Character,
                            lastAttackRoll);
                attacksAttempted++;
                if (!RollHits(
                    lastAttackRoll,
                    attacker,
                    defender,
                    EffectiveArmorClass(attacker, defender, fromBehind, backstab),
                    CombatEffectConditionService
                        .ApplyAttackerAttackRollCondition(
                            attacker.Character,
                            defender.Character) +
                        CombatEffectConditionService
                            .ApplyDefenderArmorClassCondition(
                                defender.Character,
                                attacker.Character)))
                {
                    continue;
                }

                var damageProfile = ResolveDamageProfile(
                    weapon,
                    weapon.ToAttackProfile(1),
                    defender);
                if (TryMirrorImage(defender))
                {
                    continue;
                }
                var damage = Math.Max(
                    0,
                    CombatEffectConditionService.ApplyWeaponDamageCondition(
                        attacker.Character,
                        Roll(damageProfile.Dice, damageProfile.Sides) +
                            damageProfile.Modifier,
                        defender.Character,
                        DragonSlayerReplacement(attacker.Character, defender.Character),
                        SetAttackDamageReplacement(attacker, defender, damageProfile.Modifier)));
                if (backstab)
                {
                    damage = checked(damage * BackstabMultiplier(attacker));
                }

                hits++;
                damageRolled += damage;
                var damageResult = ApplyDamage(
                    session,
                    attacker,
                    defender,
                    damage);
                damageApplied += damageResult.Applied;
                effectsRemoved.AddRange(damageResult.EffectsRemoved);
                spellInterrupted ??= damageResult.SpellInterrupted;
                targetParalyzed |= damageResult.TargetParalyzed;
                disarmedItemId ??= damageResult.DisarmedItemId;
            }
        }

        attacker.MadeAttack = true;
        if (hits > 0)
        {
            session.RecordAttackDirection(
                attacker.Character.Identity.Id,
                defender.Character.Identity.Id);
        }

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
            TargetParalyzed: targetParalyzed);
    }

    private static void ValidateAttack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        bool melee = true)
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
                defender.Character.Identity.Id) == false ||
            melee && !IsAdjacent(attacker.Position, defender.Position))
        {
            throw new InvalidOperationException("The defender is not a valid melee target.");
        }
    }

    private static bool RollHits(
        int roll,
        CombatantState attacker,
        CombatantState defender,
        int armorClass,
        int attackModifier = 0) =>
        roll > 1 &&
        roll + attackModifier + SetAttackThac0(attacker, defender) >=
            60 - armorClass;

    private static int EffectiveArmorClass(
        CombatantState attacker,
        CombatantState defender,
        bool fromBehind)
    {
        var isFromBehind = fromBehind ||
            defender.FlankCount > 1 &&
            defender.FlankSpread > 4 &&
            CombatGeometry.DirectionToward(
                attacker.Position,
                defender.Position) == defender.Facing;
        return isFromBehind ? defender.GetRearArmorClass() : defender.FrontArmorClass;
    }

    private static void RemoveInvisibility(Character character)
    {
        while (character.RemoveEffect(
                   KnownEffectIds.Invisibility))
        {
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
        var thiefLevel = attacker.Character.Progression.EffectiveLevel(6);
        var weapon = attacker.PrimaryWeapon;
        return thiefLevel > 0 &&
            (weapon is null || weapon.BackstabCapable) &&
            defender.FlankCount > 1 &&
            IsAdjacent(attacker.Position, defender.Position) &&
            (defender.Character.Appearance.IconDimensions & 0x7f) <= 1 &&
            CombatGeometry.DirectionToward(
                attacker.Position,
                defender.Position) == defender.Facing;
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
        (Math.Max(1, (int)attacker.Character.Progression.EffectiveLevel(6)) - 1) / 4 + 2;

    public bool TryParalyzeTarget(
        Character defender,
        ushort minutes)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (defender.HasEffect(KnownEffectIds.ImmuneParalysis) ||
            defender.HasEffect(KnownEffectIds.ImmuneParalysisPoison))
        {
            return false;
        }

        if (new SavingThrowService(random).Roll(
            defender,
            0,
            0).Saved)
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
        ushort minutes)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (!TryParalyzeTarget(defender.Character, minutes))
        {
            return false;
        }

        defender.EndActions();
        return true;
    }

    private (int Damage, bool Applied) ApplyParalyzingStrike(
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.ParalyzingStrike))
        {
            return (damage, false);
        }

        var applied = TryParalyzeTarget(defender, 100);

        return (0, applied);
    }

    private bool ApplyParalyzingHit(
        CombatantState attacker,
        CombatantState defender)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.ParalyzingHit))
        {
            return false;
        }

        return TryParalyzeTarget(defender, 100);
    }

    private bool ApplyGhoulParalysis(
        CombatantState attacker,
        CombatantState defender)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.GhoulParalysis) ||
            defender.Character.Identity.Race <= Race.QualinestiElf)
        {
            return false;
        }

        return TryParalyzeTarget(defender, 100);
    }

    private void ApplyPoisonHitEffects(
        CombatantState attacker,
        CombatantState defender)
    {
        var attackerCharacter = attacker.Character;
        var defenderCharacter = defender.Character;
        var poisonModifiers = new[]
        {
            (KnownEffectIds.StrongPoisonAttack, (sbyte)-2),
            (KnownEffectIds.SlightPoisonAttack, (sbyte)1),
            (KnownEffectIds.PoisonAttack, (sbyte)0),
            (KnownEffectIds.WeakPoisonAttack, (sbyte)4),
        };
        var savingThrows = new SavingThrowService(random);
        foreach (var (effect, modifier) in poisonModifiers)
        {
            if (!attackerCharacter.HasEffect(effect))
            {
                continue;
            }

            var poisonSaveModifier = (int)modifier;
            var resistance = defenderCharacter.Effects.FirstOrDefault(
                effectNode =>
                    effectNode.Id == KnownEffectIds.PoisonResistance);
            if (resistance is not null)
            {
                poisonSaveModifier = modifier < 0
                    ? 0
                    : poisonSaveModifier + resistance.Strength;
            }

            if (!savingThrows.Roll(
                    defenderCharacter,
                    0,
                    poisonSaveModifier).Saved &&
                !defenderCharacter.HasEffect(KnownEffectIds.Poisoned))
            {
                defenderCharacter.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
                defenderCharacter.Status = CreatureStatus.Dead;
                defenderCharacter.CurrentHitPoints = 0;
                defenderCharacter.InPlay = false;
                defenderCharacter.RemoveHitPointZeroEffects(effect =>
                    CombatEffectLifecycleService.ApplyRemoval(
                        defender,
                        effect));
            }
        }
    }

    private bool TryMirrorImage(CombatantState defender)
    {
        var image = defender.Character.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.MirrorImage);
        if (image is null)
        {
            return false;
        }

        var roll = random.Next(1, (image.Strength / 16) + 1);
        if (roll <= 1)
        {
            return false;
        }

        defender.Character.TryDecrementEffectStrength(KnownEffectIds.MirrorImage);

        return true;
    }

    private static int SetAttackThac0(
        CombatantState attacker,
        CombatantState defender)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.SetAttackDamage))
        {
            return attacker.EffectiveThac0;
        }

        var melee = CombatGeometry.ChebyshevDistance(
            attacker.Position,
            defender.Position) < 2;
        return attacker.Character.Progression.BaseThac0 +
            (melee
                ? CharacterCombatAdjustments.StrengthToHit(attacker.Character)
                : CharacterCombatAdjustments.DexterityMissile(attacker.Character));
    }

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

    private int? SetAttackDamageReplacement(
        CombatantState attacker,
        CombatantState defender,
        int itemPlus)
    {
        if (!attacker.Character.HasEffect(KnownEffectIds.SetAttackDamage))
        {
            return null;
        }

        var melee = CombatGeometry.ChebyshevDistance(
            attacker.Position,
            defender.Position) < 2;
        return effects.GetSetAttackDamageReplacement(
            attacker.Character,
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
            total = checked(total + random.Next(1, sides));
        }

        return total;
    }

    private (
        int Applied,
        IReadOnlyList<EffectId> EffectsRemoved,
        SpellId? SpellInterrupted,
        bool TargetParalyzed,
        ItemId? DisarmedItemId) ApplyDamage(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage)
    {
        var strike = ApplyParalyzingStrike(attacker, defender, damage);
        damage = strike.Damage;
        var targetParalyzed = strike.Applied ||
            ApplyParalyzingHit(attacker, defender) ||
            ApplyGhoulParalysis(attacker, defender);
        ApplyPoisonHitEffects(attacker, defender);
        if (defender.Character.Status == CreatureStatus.Dead &&
            !defender.Character.InPlay)
        {
            damage = 0;
        }
        if (defender.Character.HasEffect(KnownEffectIds.ProtectionFromNormalMissiles) &&
            attacker.PrimaryWeapon?.Ranged == true)
        {
            damage = 0;
        }
        damage = effects.ModifyDefenderWeaponDamage(
            defender.Character,
            damage,
            attacker.PrimaryWeapon?.DefenseFlags ?? 0);
        var holyWaterDamage = defender.Character.HasEffect(KnownEffectIds.HolyWater) &&
            attacker.Character.Inventory.Any(item =>
                item.Equipped &&
                item.Type == KnownItemTypes.HolyWaterVial)
            ? random.Next(1, 6) + 1
            : (int?)null;
        var result = CombatDamageService.Apply(
            defender,
            damage,
            attacker.Character,
            holyWaterDamage,
            attacker.PrimaryWeapon);
        if (CombatDamageService.ApplyZapAttacker(
                attacker,
                defender,
                damage) is not null)
        {
            session.ResolveHitPointZeroEffects(attacker);
        }
        var condition = session.ResolveHitPointZeroEffects(
            defender,
            attacker);
        return (
            result.Applied,
            result.EffectsRemoved,
            result.SpellInterrupted,
            targetParalyzed,
            condition?.DisarmedItemId);
    }

    private static bool IsAdjacent(CombatPosition first, CombatPosition second) =>
        Math.Max(
            Math.Abs(first.X - second.X),
            Math.Abs(first.Y - second.Y)) == 1;
}
