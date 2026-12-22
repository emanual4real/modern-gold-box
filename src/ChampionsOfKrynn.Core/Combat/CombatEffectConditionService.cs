using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatEffectConditionService
{
    private readonly CombatAdjacencyEffectService adjacency;
    private readonly CombatConditionFifteenTargetService conditionFifteen;
    private readonly FrightenAllEnemiesEffectService frightenAllEnemies;
    private readonly CombatHitPointZeroEffectService hitPointZero;
    private readonly CombatConfusionEffectService confusion;
    private readonly CombatAiSpecialEffectService aiSpecialEffects;
    private readonly IRandom random;

    public CombatEffectConditionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        adjacency = new(this.random);
        conditionFifteen = new(this.random);
        frightenAllEnemies = new(this.random);
        hitPointZero = new(this.random);
        confusion = new(this.random);
        aiSpecialEffects = new(this.random);
    }

    public CombatEffectConditionResult Dispatch(
        CombatSession session,
        CombatantState combatant,
        byte condition,
        CombatantState? attacker = null,
        CombatAiSpecialEffectContext? aiContext = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        if (!session.Combatants.Any(candidate =>
                ReferenceEquals(candidate, combatant)))
        {
            throw new ArgumentException(
                "The combatant does not belong to the session.",
                nameof(combatant));
        }
        var encountered = new List<EffectId>();
        var applied = new List<EffectId>();
        var unsupported = new List<EffectId>();
        ItemId? disarmedItemId = null;

        foreach (var effectId in GetEffectIds(condition))
        {
            // fxengine.pas:309-342 TriggerEffect: the first own node, or for
            // Silence (condition 15), protection 10' (11, 12) and Prayer
            // (10, 12) the first in-range carrier's node.
            var effect = combatant.Character.FindTriggerNode(effectId);
            if (effect is null)
            {
                continue;
            }

            encountered.Add(effectId);
            if (TryDispatch(
                    session,
                    combatant,
                    condition,
                    effect,
                    attacker,
                    aiContext,
                    out var dispatchedItemId))
            {
                applied.Add(effectId);
                disarmedItemId ??= dispatchedItemId;
            }
            else
            {
                unsupported.Add(effectId);
            }
        }

        return new(
            condition,
            combatant.Character.Identity.Id,
            encountered,
            applied,
            unsupported,
            disarmedItemId);
    }

    public static IReadOnlyList<EffectId> GetEffectIds(
        byte condition) =>
        condition switch
        {
            0 => [],
            1 => [new(EffectKind.Blinking), new(EffectKind.Invisible)],
            2 => [new(EffectKind.ParalyzeNonElves), new(EffectKind.SlightPoisonAttack), new(EffectKind.StrongPoisonAttack), new(EffectKind.ParalyzingStrike), new(EffectKind.ParalyzingTouch), new(EffectKind.PoisonAttack), new(EffectKind.WeakPoisonAttack)],
            3 => [new(EffectKind.ParalyzingTouch), new(EffectKind.PoisonAttack), new(EffectKind.WeakPoisonAttack), new(EffectKind.ParalyzingStrike), new(EffectKind.StrongPoisonAttack), new(EffectKind.SlightPoisonAttack)],
            4 => [new(EffectKind.FixedDiceAttack), new(EffectKind.Enfeeble), new(EffectKind.DragonSlayerWeapon), new(EffectKind.RangerBonusDamage), new(EffectKind.DamageEqualsHitPoints), new(EffectKind.BonusDamageVsType), new(EffectKind.Disruption)],
            5 => [new(EffectKind.CancelDamage), new(EffectKind.MirrorImage), new(EffectKind.ProtectionFromMissiles), new(EffectKind.HalfSlashingPiercing), new(EffectKind.NeedsMagicWeapon), new(EffectKind.HalfDamageFromWeaponClass), new(EffectKind.HolyWaterVulnerability), new(EffectKind.ShockAttacker)],
            6 => [new(EffectKind.ReflectSpell), new(EffectKind.CancelDamage), new(EffectKind.RingOfFireResistance), new(EffectKind.ResistCold), new(EffectKind.ResistFire), new(EffectKind.Effect102), new(EffectKind.Shield), new(EffectKind.MirrorImage), new(EffectKind.ImmuneCold), new(EffectKind.ImmuneDragonBreath), new(EffectKind.MinorGlobe)],
            7 => [new(EffectKind.Effect51), new(EffectKind.Held), new(EffectKind.Sleep), new(EffectKind.Helpless), new(EffectKind.Snakes), new(EffectKind.Befuddled)],
            8 => [new(EffectKind.FrightenAllEnemies), new(EffectKind.MagicCloak), new(EffectKind.RenewInvisibility)],
            9 => [new(EffectKind.ReflectSpell), new(EffectKind.PoisonResistance), new(EffectKind.ImmuneFear), new(EffectKind.CancelDamage), new(EffectKind.ElfResistance), new(EffectKind.ImmuneCharmSleep), new(EffectKind.ImmuneHold), new(EffectKind.ImmuneCold), new(EffectKind.ImmunePoisonHold), new(EffectKind.HalfElfResistance), new(EffectKind.MinorGlobe)],
            10 => [new(EffectKind.FixedDiceAttack), new(EffectKind.EvilStenchPenalty), new(EffectKind.MinusOneAttack), new(EffectKind.CombatBonus), new(EffectKind.Bless), new(EffectKind.Curse), new(EffectKind.Blind), new(EffectKind.Cursed), new(EffectKind.Prayer), new(EffectKind.DwarfThac0), new(EffectKind.DragonSlayerWeapon)],
            11 => [new(EffectKind.Blind), new(EffectKind.Shield), new(EffectKind.ProtectionFromEvil), new(EffectKind.ProtectionFromGood), new(EffectKind.ProtectionFromEvilRadius), new(EffectKind.ProtectionFromGoodRadius), new(EffectKind.StinkingCough)],
            12 => SavingThrowConditionService.EffectIds,
            13 => [new(EffectKind.Feebleminded), new(EffectKind.DisarmAttacker), new(EffectKind.ReviveAsMad), new(EffectKind.AnimateDeadTransformation), new(EffectKind.AcidPoolOnFall)],
            14 => [new(EffectKind.Entangled), new(EffectKind.BreathBolt), new(EffectKind.RegenerateThree), new(EffectKind.ResistColdElectricity), new(EffectKind.StoredFireball), new(EffectKind.RandomDispelMagic), new(EffectKind.DispellingEvil), new(EffectKind.Effect90), new(EffectKind.Effect104)],
            15 => [new(EffectKind.EvilStench), new(EffectKind.GateInDeadAllies), new(EffectKind.FrightenAdjacent), new(EffectKind.ZapAdjacentEnemy), new(EffectKind.BurstAroundSelf), new(EffectKind.Silence), new(EffectKind.StinkingCough), new(EffectKind.Charm), new(EffectKind.Berserk)],
            16 => [new(EffectKind.Invisible), new(EffectKind.Blinking), new(EffectKind.DwarfArmorClassVsGiants), new(EffectKind.MagicCloak)],
            17 => [new(EffectKind.Bless), new(EffectKind.Curse), new(EffectKind.Charm)],
            18 => [KnownEffectIds.Hasted, KnownEffectIds.Slowed],
            19 => [new(EffectKind.SpiritualHammer), new(EffectKind.RenewInvisibility), new(EffectKind.Charm)],
            20 => [new(EffectKind.FireShieldHot), new(EffectKind.FireShieldCold)],
            21 => [new(EffectKind.Confused)],
            22 or 23 => [],
            24 => [new(EffectKind.FrightenAllEnemies)],
            _ => throw new ArgumentOutOfRangeException(
                nameof(condition)),
        };

    /// <summary>
    /// Condition 17 (MORALE) for a combatant: as the character overload,
    /// but EffCharm's first call on a node also clears the combatant's
    /// target and moves its side (effhndlr.pas:835-856, see
    /// <see cref="CombatEffectLifecycleService.RunCharmHandler"/>).
    /// </summary>
    public static int ApplyMoraleCondition(
        CombatantState combatant,
        int morale)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return ApplyMoraleCondition(
            combatant.Character,
            morale,
            charm => CombatEffectLifecycleService.RunCharmHandler(
                combatant,
                charm));
    }

    /// <remarks>
    /// Character only: Charm's first call changes the character but not a
    /// combatant's side or target. Use the combatant overload in combat.
    /// </remarks>
    public static int ApplyMoraleCondition(
        Character character,
        int morale) =>
        ApplyMoraleCondition(character, morale, null);

    private static int ApplyMoraleCondition(
        Character character,
        int morale,
        Action<ActiveEffect>? runCharm)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(morale);
        foreach (var effectId in GetEffectIds(17))
        {
            var effect = character.Effects.FirstOrDefault(
                candidate => candidate.Id == effectId);
            if (effect is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Bless)
            {
                morale += 5;
            }
            else if (effectId == KnownEffectIds.Curse)
            {
                morale = Math.Max(0, morale - 5);
            }
            else if (effectId == KnownEffectIds.Charm)
            {
                if (runCharm is not null)
                {
                    runCharm(effect);
                }
                else
                {
                    character.CallEffectHandler(
                        effectId,
                        effect,
                        removed: false);
                }
                morale = 100;
            }
        }

        return morale;
    }

    public static int ApplyRateCondition(
        Character character,
        int rate,
        EffectModifierKind kind,
        Action? onAged = null,
        bool applyAging = true)
    {
        return new RateEffectService().Apply(
            character,
            rate,
            kind,
            onAged,
            applyAging);
    }

    /// <summary>
    /// Condition 18 for a combatant: a first Haste trigger records the
    /// source's 'ages' creature message (effhndlr.pas:1127) through the
    /// combatant's session event sink.
    /// </summary>
    public static int ApplyRateCondition(
        CombatantState combatant,
        int rate,
        EffectModifierKind kind)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return ApplyRateCondition(
            combatant.Character,
            rate,
            kind,
            () => combatant.EventSink?.Invoke(
                new CombatCreatureMessageEvent(
                    combatant.Character.Identity.Id,
                    "ages",
                    Pause: true)));
    }

    public static int ApplyDamageCondition(
        Character character,
        int damage,
        DamageElement element,
        bool saved)
    {
        return new ElementVulnerabilityService().Apply(
            character,
            damage,
            element,
            saved);
    }

    /// <param name="attackerModifier">
    /// The condition-10 change AttackRoll makes to gAttackRoll before
    /// condition 16 runs (fxengine.pas:571-572), so the defender's
    /// handlers see it. Callers that add it afterwards pass 0.
    /// </param>
    public static int ApplyDefenderAttackRollCondition(
        CombatantState defender,
        Character? attacker,
        int roll,
        int attackerModifier = 0)
    {
        ArgumentNullException.ThrowIfNull(defender);
        if (roll == 1)
        {
            return 1;
        }

        var adjustedRoll =
            (roll == 20 ? 100 : roll) + attackerModifier;
        foreach (var effectId in GetEffectIds(16))
        {
            var effect = defender.Character.Effects.FirstOrDefault(
                candidate => candidate.Id == effectId);
            if (effect is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Invisibility)
            {
                if (attacker is null ||
                    !attacker.HasEffect(
                        KnownEffectIds.DetectInvisibility))
                {
                    adjustedRoll -= 4;
                }
            }
            else if (effectId == KnownEffectIds.Blinking)
            {
                if (unchecked((byte)defender.Initiative) == 0)
                {
                    adjustedRoll = -1;
                }
            }
            else if (effectId == KnownEffectIds.DwarfGiantDefense &&
                // effhndlr.pas:1275 reads GDVars.curChar, which both
                // AttackRoll callers set to the attacker (cbtacts.pas:923,
                // magic.pas:860).
                attacker is not null &&
                (attacker.Identity.CharacterType & 0x04) != 0)
            {
                adjustedRoll -= 4;
            }
            else if (effectId == KnownEffectIds.Displaced &&
                adjustedRoll != 0 &&
                defender.Character.TryMarkEffectStrengthBit(
                    KnownEffectIds.Displaced,
                    0x10))
            {
                adjustedRoll = -1;
            }
        }

        return adjustedRoll;
    }

    public static bool IsTargetVetoed(
        CombatantState target,
        Character attacker)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(attacker);
        foreach (var effectId in GetEffectIds(1))
        {
            if (!target.Character.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.Blinking &&
                unchecked((byte)target.Initiative) == 0)
            {
                return true;
            }

            if (effectId == KnownEffectIds.Invisibility &&
                !attacker.HasEffect(
                    KnownEffectIds.DetectInvisibility))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// fxengine.pas:419-421 condition 10: the change the attacker's handlers
    /// make to gAttackRoll, in source order, each ID once from its trigger
    /// node (fxengine.pas:309-342, so Prayer may come from an in-range
    /// carrier's aura and gives that carrier's side).
    /// </summary>
    /// <param name="combatTarget">
    /// The attacker's own combat target (combatAddr^.target), which
    /// EffDwarfHitBonus reads in place of the creature being attacked
    /// (effhndlr.pas:999-1001). Null when the attacker has none: the source
    /// reads through the nil pointer.
    /// SOURCE DEFECT (effhndlr.pas:999-1000): no nil check on that target.
    /// C# cannot read through null, so the attack's defender stands in.
    /// </param>
    public static int ApplyAttackerAttackRollCondition(
        Character attacker,
        Character defender,
        Character? combatTarget = null)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        var modifier = 0;
        var modifiers = new EffectModifierService();
        foreach (var effectId in GetEffectIds(10))
        {
            var node = attacker.FindTriggerNode(effectId);
            if (node is null)
            {
                continue;
            }

            modifier += modifiers.GetEffectModifier(
                attacker,
                effectId,
                EffectModifierKind.AttackRoll,
                opposingCharacter:
                    effectId == KnownEffectIds.DwarfHitBonus
                        ? combatTarget ?? defender
                        : defender,
                node: node);
        }

        return modifier;
    }

    /// <summary>
    /// fxengine.pas:424-426 condition 11: the change the defender's handlers
    /// make to gAttackRoll (Blind -4, effhndlr.pas:1056-1058; protection
    /// from evil/good -2 against the matching alignment, lines 809-825),
    /// each ID once from its trigger node; 45 and 46 may come from an
    /// in-range carrier's aura (fxengine.pas:322-338).
    /// </summary>
    /// <remarks>
    /// Callers must not add this to an attack roll: both source call sites
    /// (cbtacts.pas:817, magic.pas:859) run condition 11 before AttackRoll
    /// draws a fresh gAttackRoll (fxengine.pas:568), so the change never
    /// reaches a hit test.
    /// SOURCE DEFECT (cbtacts.pas:817, magic.pas:859, fxengine.pas:568):
    /// protection from evil/good therefore never penalises an attack
    /// roll, and Blind only through the armor class it lowers. Kept.
    /// </remarks>
    public static int ApplyDefenderArmorClassCondition(
        Character defender,
        Character attacker)
    {
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(attacker);
        var modifier = 0;
        foreach (var effectId in GetEffectIds(11))
        {
            if (defender.FindTriggerNode(effectId) is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.Blind)
            {
                modifier -= 4;
            }
            else if (effectId.ChampionsNumber is 8 or 45 &&
                attacker.Identity.Alignment is 2 or 5 or 8)
            {
                modifier -= 2;
            }
            else if (effectId.ChampionsNumber is 9 or 46 &&
                attacker.Identity.Alignment is 0 or 3 or 6)
            {
                modifier -= 2;
            }
        }

        return modifier;
    }

    public static int ApplyWeaponDamageCondition(
        Character attacker,
        int damage,
        Character defender,
        int? dragonSlayerReplacement = null,
        int? setAttackReplacement = null)
    {
        return new EffectModifierService().ModifyWeaponDamage(
            attacker,
            damage,
            defender,
            dragonSlayerReplacement,
            setAttackReplacement);
    }

    private bool TryDispatch(
        CombatSession session,
        CombatantState combatant,
        byte condition,
        ActiveEffect effect,
        CombatantState? attacker,
        CombatAiSpecialEffectContext? aiContext,
        out ItemId? disarmedItemId)
    {
        disarmedItemId = null;
        if (condition == 14 &&
            effect.Id.ChampionsNumber is 6 or 85 or 84 or 83 or 78 or 74 or 4 or 90 or 104)
        {
            if (aiContext is null)
            {
                return false;
            }

            _ = aiSpecialEffects.Apply(
                    session,
                    combatant,
                    effect.Id,
                    aiContext);
            return true;
        }

        if (condition == 6 &&
            effect.Id.ChampionsNumber is
                71 or 59 or 61 or 10 or 20 or 102 or
                17 or 28 or 98 or 73 or 63)
        {
            return true;
        }

        if (condition == 9 &&
            effect.Id.ChampionsNumber is
                71 or 116 or 92 or 59 or 95 or 96 or
                97 or 98 or 99 or 18 or 63)
        {
            return true;
        }

        if (condition == 17 &&
            effect.Id.ChampionsNumber is 1 or 2 or 11)
        {
            return combatant.Character.CallEffectHandler(
                effect.Id,
                effect,
                removed: false);
        }

        if (condition == 1 &&
            (effect.Id == KnownEffectIds.Blinking ||
             effect.Id == KnownEffectIds.Invisibility))
        {
            return true;
        }

        if (condition is 2 or 3 &&
            effect.Id.ChampionsNumber is 88 or 87 or 86 or 81 or 69 or 64 or 65)
        {
            return true;
        }

        if (condition == 4 &&
            effect.Id.ChampionsNumber is 7 or 29 or 75 or 105 or 114 or 115 or 117)
        {
            return true;
        }

        if (condition == 5 &&
            effect.Id.ChampionsNumber is 59 or 28 or 41 or 100 or 103 or 93 or 101 or 112)
        {
            return true;
        }

        if (condition == 10 &&
            effect.Id.ChampionsNumber is
                7 or 118 or 119 or 57 or 1 or 2 or
                33 or 36 or 49 or 26 or 75)
        {
            return true;
        }

        if (condition == 11 &&
            (effect.Id == KnownEffectIds.Blind ||
             effect.Id == KnownEffectIds.Shield ||
             effect.Id.ChampionsNumber is 8 or 9 or 45 or 46 ||
             effect.Id == KnownEffectIds.Coughing))
        {
            return true;
        }

        if (condition == 12 &&
            SavingThrowConditionService.EffectIds.Contains(
                effect.Id))
        {
            return true;
        }

        if (condition == 18 &&
            (effect.Id == KnownEffectIds.Hasted ||
             effect.Id == KnownEffectIds.Slowed))
        {
            return true;
        }

        if (condition == 20 &&
            (effect.Id == KnownEffectIds.FireVulnerable ||
             effect.Id == KnownEffectIds.ColdVulnerable))
        {
            return true;
        }

        if (condition == 21 &&
            effect.Id == KnownEffectIds.Confusion)
        {
            confusion.Trigger(session, combatant);
            return true;
        }

        if (condition == 16 &&
            effect.Id.ChampionsNumber is 25 or 37 or 47 or 89)
        {
            return true;
        }

        if (condition == 13 &&
            effect.Id.ChampionsNumber is 68 or 67 or 13 or 32 or 70)
        {
            disarmedItemId = hitPointZero.Apply(
                session,
                combatant,
                effect.Id,
                attacker);
            return true;
        }

        if (condition is 8 or 24 &&
            effect.Id == KnownEffectIds.FrightenAllEnemies)
        {
            frightenAllEnemies.Apply(session, combatant);
            return true;
        }

        if (condition == 8 &&
            effect.Id == KnownEffectIds.Displaced)
        {
            combatant.Character.ClearEffectStrengthBit(
                KnownEffectIds.Displaced,
                0x10);
            return true;
        }

        if ((condition == 8 || condition == 19) &&
            effect.Id == KnownEffectIds.RenewInvisibility)
        {
            combatant.Character.AddEffect(new(
                KnownEffectIds.Invisibility,
                1,
                12,
                0));
            return true;
        }

        if (condition == 7 &&
            effect.Id == KnownEffectIds.SticksToSnakes)
        {
            // fxengine.pas:406 TriggerEffect(cr, 3) at the turn start
            // (combat.pas:200 CreatureAction): EffSticksToSnakes
            // (effhndlr.pas:767-781) on the first effect 3, with its
            // 'is fighting with snakes' message, then EndActions.
            session.RunSticksToSnakesHandler(combatant);
            return true;
        }

        if (condition == 7 &&
            effect.Id.ChampionsNumber is 27 or 31 or 51 or 52 or 53)
        {
            CombatEffectLifecycleService.ApplyAddition(
                combatant,
                effect.Id);
            return true;
        }

        if (condition == 15 &&
            effect.Id is var id &&
            (id == KnownEffectIds.Silence ||
             id == KnownEffectIds.Coughing))
        {
            CombatEffectLifecycleService.ApplyAddition(
                combatant,
                effect.Id);
            return true;
        }

        if (condition == 15 &&
            effect.Id ==
            KnownEffectIds.ZapNearbyEnemy)
        {
            adjacency.ApplyZapNearbyEnemy(
                session,
                combatant);
            return true;
        }

        if (condition == 15 &&
            effect.Id == KnownEffectIds.DragonFear)
        {
            new DragonFearEffectService(random)
                .Apply(session, combatant);
            return true;
        }

        if (condition == 15 &&
            effect.Id == KnownEffectIds.GateInDeadAllies)
        {
            conditionFifteen.GateInDeadAllies(
                session,
                combatant);
            return true;
        }

        if (condition == 15 &&
            effect.Id == KnownEffectIds.EvilStench)
        {
            conditionFifteen.ApplyEvilStench(
                session,
                combatant);
            return true;
        }

        if (condition == 15 &&
            effect.Id == KnownEffectIds.Berserk)
        {
            BerserkEffectService.Apply(
                session,
                combatant);
            return true;
        }

        if (condition == 15 &&
            effect.Id == KnownEffectIds.Immolate)
        {
            adjacency.ApplyImmolate(
                session,
                combatant);
            return true;
        }

        if ((condition == 15 || condition == 19) &&
            effect.Id == KnownEffectIds.Charm)
        {
            // effhndlr.pas:835-856: the first call on a node also clears
            // the target and moves the side (CountTeams).
            return CombatEffectLifecycleService.RunCharmHandler(
                combatant,
                effect);
        }

        if (condition == 19 &&
            effect.Id ==
            KnownEffectIds.SpiritualHammer)
        {
            SpiritualHammerService.EnsureItem(
                combatant.Character,
                combatant.StatsRecalculation);
            return true;
        }

        return false;
    }
}
