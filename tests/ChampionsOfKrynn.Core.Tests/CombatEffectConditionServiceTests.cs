using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatEffectConditionServiceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(22)]
    [InlineData(23)]
    public void SourceNoOpConditionsDispatchNothing(byte condition)
    {
        // fxengine.pas:374, condition values 0/22/23 have no TriggerEffect calls.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Berserk,
            0,
            1,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, condition);

        Assert.Empty(result.Encountered);
        Assert.Empty(result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionFourteenAppliesDragonBreathAndEndsActions()
    {
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Player,
            new(2, 1));
        creature.Character.AddEffect(new(
            new(EffectKind.ColdBreath),
            0,
            5,
            0));
        var session = new CombatSession(
            [creature, target],
            new FixedRandom(1),
            arenaMap: new CombatArenaState(23));
        session.Start();
        creature.Initiative = 5;
        creature.Movement = 10;

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                creature,
                14,
                aiContext: new(
                    target.Position,
                    [target]));

        Assert.Equal(
            [new EffectId(EffectKind.ColdBreath)],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.False(target.IsInPlay);
        Assert.Equal(0, creature.Initiative);
        Assert.Equal(0, creature.Movement);
        Assert.Equal(0, Assert.Single(
            creature.Character.Effects,
            effect => effect.Id == new EffectId(EffectKind.ColdBreath)).Strength);
    }

    // DECIDED (user, 2026-12-24, MG-1): DKK's Entangle; DKK gdconsts.pas fires it under condition 7, at the start of a turn.
    [Fact]
    public void AnEntangledCreatureLosesItsTurn()
    {
        var creature = Combatant(1, CombatSide.Enemy, new(1, 1));
        var target = Combatant(2, CombatSide.Player, new(5, 5));
        creature.Character.AddEffect(new(new(EffectKind.Entangled), 0, 5, 0));
        var session = new CombatSession([creature, target], new FixedRandom(1), arenaMap: new CombatArenaState(23));
        session.Start();
        creature.Initiative = 5;
        creature.Movement = 10;

        new CombatEffectConditionService(new FixedRandom(1)).Dispatch(session, creature, 7);

        Assert.Equal(0, creature.Initiative);
        Assert.Equal(0, creature.Movement);
    }

    [Fact]
    public void ConditionFourteenRemovesOneUseFireballEffect()
    {
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Player,
            new(2, 1));
        creature.Character.AddEffect(new(
            new(EffectKind.StoredFireball),
            0,
            1,
            0));
        var session = new CombatSession(
            [creature, target],
            new FixedRandom(1));
        session.Start();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                creature,
                14,
                aiContext: new(
                    target.Position,
                    [target]));

        Assert.Equal(
            [new EffectId(EffectKind.StoredFireball)],
            result.Applied);
        Assert.False(creature.Character.HasEffect(new(EffectKind.StoredFireball)));
        Assert.False(target.IsInPlay);
    }

    [Theory]
    [InlineData(1, 85)]
    [InlineData(20, 55)]
    public void ThrowFireballResolvesSpellFortySevenOnEveryCreatureNearThePick(
        int roll,
        int expectedHitPoints)
    {
        // magic.pas:2374-2394 EffThrowFireball: SelectCombatTargets(47)
        // picks an enemy (cbtacts.pas:1087) and lists every creature
        // within 3 cells of it, of either side (cbtacts.pas:1201-1210).
        // ResolveSpell(47, 0, False, RollDamageDice(15, 6), 9, ''): a
        // save of type 4 halves the damage (15 at roll 1; 90 / 2 at 20).
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Player,
            new(5, 1));
        var creatureAlly = Combatant(
            3,
            CombatSide.Enemy,
            new(6, 1));
        foreach (var combatant in new[] { creature, target, creatureAlly })
        {
            combatant.Character.MaximumHitPoints = 100;
            combatant.Character.CurrentHitPoints = 100;
        }
        creature.Character.AddEffect(new(
            new(EffectKind.StoredFireball),
            0,
            1,
            0));
        var session = new CombatSession(
            [creature, target, creatureAlly],
            new FixedRandom(roll));
        session.Start();
        _ = session.TakeEvents();
        creature.Initiative = 5;

        var result = new CombatEffectConditionService(
            new FixedRandom(roll))
            .Dispatch(
                session,
                creature,
                14,
                aiContext: new(
                    target.Position,
                    [target]));

        Assert.Equal([new EffectId(EffectKind.StoredFireball)], result.Applied);
        Assert.False(creature.Character.HasEffect(new(EffectKind.StoredFireball)));
        Assert.Equal(expectedHitPoints, target.Character.CurrentHitPoints);
        Assert.Equal(
            expectedHitPoints,
            creatureAlly.Character.CurrentHitPoints);
        Assert.Equal(100, creature.Character.CurrentHitPoints);
        // AcquireTarget sets the creature's combat target; actions go on.
        Assert.Equal(target.Character.Identity.Id, creature.TargetId);
        Assert.Equal(5, creature.Initiative);
        var message = Assert.Single(
            session.TakeEvents().OfType<
                ChampionsOfKrynn.Core.Combat.Events.CombatCreatureMessageEvent>(),
            candidate => candidate.Text == "throws a fireball");
        Assert.Equal(creature.Character.Identity.Id, message.Creature);
        Assert.True(message.Pause);
    }

    [Fact]
    public void ThrowFireballWithNoTargetInRangeKeepsTheEffect()
    {
        // magic.pas:2383: with no pick, EffThrowFireball exits before the
        // message, the damage and RemoveEffect. CalcSpellRange(47) for a
        // level-0 caster is rangeBase 10.
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Player,
            new(20, 1));
        creature.Character.AddEffect(new(
            new(EffectKind.StoredFireball),
            0,
            1,
            0));
        var session = new CombatSession(
            [creature, target],
            new FixedRandom(1));
        session.Start();
        _ = session.TakeEvents();

        _ = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                creature,
                14,
                aiContext: new(
                    target.Position,
                    [target]));

        Assert.True(creature.Character.HasEffect(new(EffectKind.StoredFireball)));
        Assert.Equal(10, target.Character.CurrentHitPoints);
        Assert.DoesNotContain(
            session.TakeEvents().OfType<
                ChampionsOfKrynn.Core.Combat.Events.CombatCreatureMessageEvent>(),
            candidate => candidate.Text == "throws a fireball");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(74)]
    [InlineData(84)]
    [InlineData(85)]
    [InlineData(83)]
    [InlineData(90)]
    [InlineData(104)]
    public void ConditionFourteenRunsRemainingSpecialEffectHandlers(
        byte effectId)
    {
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Player,
            new(2, 1));
        creature.Character.AddEffect(new(
            EffectId.FromChampions(effectId),
            0,
            effectId == 4 ? (byte)3 : (byte)1,
            0));
        var session = new CombatSession(
            [creature, target],
            new FixedRandom(1),
            arenaMap: new CombatArenaState(23));
        session.Start();
        creature.Initiative = 5;

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                creature,
                14,
                aiContext: new(
                    target.Position,
                    [target]));

        Assert.Equal(
            [EffectId.FromChampions(effectId)],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(
            effectId == 74 ? 5 : 0,
            creature.Initiative);
    }

    [Fact]
    public void ConditionNinePreservesEffectApplicationOrder()
    {
        var (session, target) = Encounter();
        foreach (var id in new[]
                 {
                     KnownEffectIds.MinorGlobe,
                     KnownEffectIds.HalfElfResistance,
                     KnownEffectIds.ImmuneParalysisPoison,
                     KnownEffectIds.ImmuneCold,
                     KnownEffectIds.ImmuneParalysis,
                     KnownEffectIds.ImmuneSleepCharm,
                     KnownEffectIds.ElfResistance,
                     KnownEffectIds.CancelDamage,
                     KnownEffectIds.GenericNoOpNinetyTwo,
                     KnownEffectIds.PoisonResistance,
                     KnownEffectIds.ReflectSpell,
                 })
        {
            target.Character.AddEffect(new(id, 0, 1, 0));
        }

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, target, 9);

        Assert.Equal(
            [
                KnownEffectIds.ReflectSpell,
                KnownEffectIds.PoisonResistance,
                KnownEffectIds.GenericNoOpNinetyTwo,
                KnownEffectIds.CancelDamage,
                KnownEffectIds.ElfResistance,
                KnownEffectIds.ImmuneSleepCharm,
                KnownEffectIds.ImmuneParalysis,
                KnownEffectIds.ImmuneCold,
                KnownEffectIds.ImmuneParalysisPoison,
                KnownEffectIds.HalfElfResistance,
                KnownEffectIds.MinorGlobe,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionNineCancelsParalysis()
    {
        var target = Combatant(
            1,
            CombatSide.Enemy,
            new(2, 1));
        var caster = Combatant(
            2,
            CombatSide.Player,
            new(1, 1));
        target.Character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            1,
            0));
        var spell = new SpellDefinition(
            new((SpellKind)200),
            3,
            Area: 4,
            Effect: EffectKind.Held);

        var result =
            new CombatEffectApplicationConditionService(
                new FixedRandom(1))
                .Apply(
                    target.Character,
                    caster.Character,
                    spell,
                    new(EffectKind.Held),
                    3,
                    DamageElement.None,
                    out var reflected);

        Assert.False(reflected);
        Assert.Null(result);
    }

    [Fact]
    public void ConditionSixPreservesIncomingDamageOrder()
    {
        var (session, target) = Encounter();
        foreach (var id in new[]
                 {
                     KnownEffectIds.MinorGlobe,
                     KnownEffectIds.ImmuneBreath,
                     KnownEffectIds.ImmuneCold,
                     KnownEffectIds.MirrorImage,
                     KnownEffectIds.Shield,
                     KnownEffectIds.GenericNoOpNinetyTwo,
                     new EffectId(EffectKind.Effect102),
                     new EffectId(EffectKind.ResistFire),
                     KnownEffectIds.ResistCold,
                     KnownEffectIds.RingFireRes,
                     KnownEffectIds.CancelDamage,
                     KnownEffectIds.ReflectSpell,
                 })
        {
            target.Character.AddEffect(new(id, 0, 1, 0));
        }

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, target, 6);

        Assert.Equal(
            [
                KnownEffectIds.ReflectSpell,
                KnownEffectIds.CancelDamage,
                KnownEffectIds.RingFireRes,
                KnownEffectIds.ResistCold,
                new EffectId(EffectKind.ResistFire),
                new EffectId(EffectKind.Effect102),
                KnownEffectIds.Shield,
                KnownEffectIds.MirrorImage,
                KnownEffectIds.ImmuneCold,
                KnownEffectIds.ImmuneBreath,
                KnownEffectIds.MinorGlobe,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionSixAppliesMagicResistanceAndShieldCancellation()
    {
        var target = Combatant(
            1,
            CombatSide.Enemy,
            new(2, 1));
        var caster = Combatant(
            2,
            CombatSide.Player,
            new(1, 1));
        target.Character.Runtime.MagicResistance = 90;
        target.Character.AddEffect(new(
            KnownEffectIds.Shield,
            0,
            1,
            0));
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(SpellKind.MagicMissile));

        var result =
            new CombatIncomingDamageEffectService(
                new SequenceRandom(1))
                .Apply(
                    target,
                    caster,
                    spell,
                    10,
                    1,
                    8,
                    new(EffectKind.Poisoned),
                    11,
                    saved: false,
                    multiTarget: false);

        Assert.Equal(0, result.Damage);
        Assert.Null(result.PendingEffect);
        Assert.Same(target, result.Target);
    }

    [Fact]
    public void ConditionSixReflectsLargeAreaSpell()
    {
        var target = Combatant(
            1,
            CombatSide.Enemy,
            new(2, 1));
        var caster = Combatant(
            2,
            CombatSide.Player,
            new(1, 1));
        target.Character.AddEffect(new(
            KnownEffectIds.ReflectSpell,
            0,
            1,
            0));
        var spell = new SpellDefinition(
            new((SpellKind)200),
            3,
            Area: 15,
            Effect: EffectKind.Poisoned);

        var result =
            new CombatIncomingDamageEffectService(
                new FixedRandom(1))
                .Apply(
                    target,
                    caster,
                    spell,
                    10,
                    1,
                    8,
                    new(EffectKind.Poisoned),
                    3,
                    saved: false,
                    multiTarget: false);

        Assert.Same(caster, result.Target);
        Assert.Equal(10, result.Damage);
        Assert.Equal(new EffectId(EffectKind.Poisoned), result.PendingEffect);
    }

    [Fact]
    public void ConditionFivePreservesDefenderDamageOrder()
    {
        var (session, defender) = Encounter();
        foreach (var id in new[]
                 {
                     KnownEffectIds.ZapAttacker,
                     KnownEffectIds.HolyWater,
                     KnownEffectIds.HalfPierceBash,
                     KnownEffectIds.NeedMagicWeapon,
                     KnownEffectIds.HalfSlashPierce,
                     KnownEffectIds.ProtectionFromNormalMissiles,
                     KnownEffectIds.MirrorImage,
                     KnownEffectIds.CancelDamage,
                 })
        {
            defender.Character.AddEffect(new(id, 0, 1, 0));
        }

        var result = new CombatEffectConditionService(
            new FixedRandom(20))
            .Dispatch(session, defender, 5);

        Assert.Equal(
            [
                KnownEffectIds.CancelDamage,
                KnownEffectIds.MirrorImage,
                KnownEffectIds.ProtectionFromNormalMissiles,
                KnownEffectIds.HalfSlashPierce,
                KnownEffectIds.NeedMagicWeapon,
                KnownEffectIds.HalfPierceBash,
                KnownEffectIds.HolyWater,
                KnownEffectIds.ZapAttacker,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PostHitConditionsPreservePhaseOrder(byte condition)
    {
        var (session, attacker) = Encounter();
        foreach (var id in new[]
                 {
                     KnownEffectIds.GhoulParalysis,
                     KnownEffectIds.StrongPoisonAttack,
                     KnownEffectIds.SlightPoisonAttack,
                     KnownEffectIds.ParalyzingStrike,
                     KnownEffectIds.ParalyzingHit,
                     KnownEffectIds.PoisonAttack,
                     KnownEffectIds.WeakPoisonAttack,
                 })
        {
            attacker.Character.AddEffect(new(id, 0, 1, 0));
        }

        var result = new CombatEffectConditionService(
            new FixedRandom(20))
            .Dispatch(session, attacker, condition);

        // fxengine.pas TriggerEffectsWithCondition: condition 2 runs 88, 87,
        // 86, 81, 69, 64, 65 and condition 3 runs 69, 64, 65, 81, 86, 87.
        // effhndlr.pas:2203-2204: 86 is Strong, 87 Slight Poison Attack.
        Assert.Equal(
            condition == 2
                ? new[]
                {
                    KnownEffectIds.GhoulParalysis,
                    KnownEffectIds.SlightPoisonAttack,
                    KnownEffectIds.StrongPoisonAttack,
                    KnownEffectIds.ParalyzingStrike,
                    KnownEffectIds.ParalyzingHit,
                    KnownEffectIds.PoisonAttack,
                    KnownEffectIds.WeakPoisonAttack,
                }
                : new[]
                {
                    KnownEffectIds.ParalyzingHit,
                    KnownEffectIds.PoisonAttack,
                    KnownEffectIds.WeakPoisonAttack,
                    KnownEffectIds.ParalyzingStrike,
                    KnownEffectIds.StrongPoisonAttack,
                    KnownEffectIds.SlightPoisonAttack,
                },
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionFourAppliesWeaponDamageEffectsInSourceOrder()
    {
        // fxengine.pas:383-386: 7,29,75,105,114,115,117.
        var wielder = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1),
            characterType: 0x2a);
        var session = new CombatSession([wielder, target], new FixedRandom(1));
        var attacker = wielder.Character;
        var defender = target.Character;
        attacker.AddEffect(new(KnownEffectIds.Disruption, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.TypeDamageBonus, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.Dragonlance, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.RangerDamageBonus, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.DragonSlayer, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.Enfeebled, 0, 1, 0));
        attacker.AddEffect(new(KnownEffectIds.SetAttackDamage, 0, 1, 0));
        attacker.Progression.SetClassLevel(
            (int)CharacterClass.Ranger,
            2);
        attacker.CurrentHitPoints = 7;
        defender.Runtime.TargetFlags = 1;
        defender.Runtime.LevelUndead = 0;

        wielder.Target = target;
        session.Effects.State.CurrentDamage = 100;
        EffectTestRolls.Roll(session, EffectCondition.WeaponDamageAttacker, wielder, wielder);
        var damage = session.Effects.State.CurrentDamage;

        Assert.Equal(20, damage);
    }

    [Fact]
    public void ConditionTwelvePreservesSavingThrowOrder()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.ColdVulnerable,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Shield,
            0,
            1,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, 12);

        Assert.Equal(
            [
                KnownEffectIds.Shield,
                KnownEffectIds.ImmuneParalysisPoison,
                KnownEffectIds.ColdVulnerable,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionElevenAppliesBlindAndProtectionArmorClassHandlers()
    {
        var (session, defender) = Encounter();
        var attacker = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1),
            2);
        defender.Character.AddEffect(new(KnownEffectIds.Coughing, 0, 1, 0));
        defender.Character.AddEffect(new(new(EffectKind.ProtectionFromEvilRadius), 0, 1, 0));
        defender.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Shield, 0, 1, 0));
        defender.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, defender, 11);
        var modifier = EffectTestRolls.Roll(session, EffectCondition.DefenderArmorClass, defender, attacker);

        Assert.Equal(
            [
                KnownEffectIds.Blind,
                KnownEffectIds.Shield,
                new EffectId(EffectKind.ProtectionFromEvil),
                new EffectId(EffectKind.ProtectionFromEvilRadius),
                KnownEffectIds.Coughing,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(-8, modifier);
    }

    [Fact]
    public void ConditionTenUsesSourceAttackModifierOrderAndFirstNode()
    {
        var (session, attacker) = Encounter();
        var defender = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        attacker.Character.AddEffect(new(KnownEffectIds.Curse, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Bless, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Bless, 0, 2, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.CombatBonus, 0, 1, 0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, attacker, 10);
        var modifier = EffectTestRolls.AttackerModifier(session, attacker, defender);

        Assert.Equal(
            [
                KnownEffectIds.CombatBonus,
                KnownEffectIds.Bless,
                KnownEffectIds.Curse,
                KnownEffectIds.Blind,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
        // effhndlr.pas: CombatBonus +2, Bless +1, Curse -1, Blind -4.
        Assert.Equal(-2, modifier);
    }

    [Theory]
    [InlineData(0, 0x80, 1)]
    [InlineData(0x80, 0, 0)]
    public void DwarfHitBonusReadsTheAttackersCombatTargetNotTheDefender(
        byte defenderType,
        byte combatTargetType,
        int expected)
    {
        // effhndlr.pas:999-1001: effectScratch.other is
        // combatAddr^.target, whatever creature the roll is against.
        var attacker = Combatant(1, CombatSide.Player, new(1, 1));
        var defender = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1),
            characterType: defenderType);
        var combatTarget = Combatant(
            3,
            CombatSide.Enemy,
            new(3, 1),
            characterType: combatTargetType);
        attacker.Character.AddEffect(
            new(KnownEffectIds.DwarfHitBonus, 0, 1, 0));

        var session = new CombatSession([attacker, defender, combatTarget], new FixedRandom(1));

        var modifier = EffectTestRolls.AttackerModifier(session, attacker, combatTarget);

        Assert.Equal(expected, modifier);
    }

    [Fact]
    public void DwarfHitBonusNeedsACombatTarget()
    {
        // SOURCE DEFECT (effhndlr.pas:999-1000): a nil combat target is read through; C# does nothing instead.
        var attacker = Combatant(1, CombatSide.Player, new(1, 1));
        var defender = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1),
            characterType: 0x80);
        attacker.Character.AddEffect(
            new(KnownEffectIds.DwarfHitBonus, 0, 1, 0));
        var session = new CombatSession([attacker, defender], new FixedRandom(1));

        Assert.Equal(0, EffectTestRolls.Roll(session, EffectCondition.AttackRollAttacker, attacker, attacker));
    }

    [Theory]
    [InlineData(0, 0, 5)]
    [InlineData(15, 3, 0)]
    [InlineData(15, 4, 5)]
    public void ConditionSixMinorGlobeStopsOnlyRealSpellsBelowLevelFour(
        byte spellId,
        byte level,
        int expectedDamage)
    {
        // effhndlr.pas:1404: currentSpell > 0 and spellTbl level < 4; a
        // monster's breath has no current spell.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Enemy, new(2, 1));
        target.Character.AddEffect(
            new(KnownEffectIds.MinorGlobe, 0, 1, 0));

        var result = new CombatIncomingDamageEffectService(
            new FixedRandom(100))
            .Apply(
                target,
                caster,
                new SpellDefinition(SpellId.FromChampions(spellId), level),
                5,
                0,
                0,
                null,
                1,
                false,
                false);

        Assert.Equal(expectedDamage, result.Damage);
    }

    [Theory]
    [InlineData(DamageElement.Cold, true)]
    [InlineData(DamageElement.Fire, false)]
    [InlineData(DamageElement.None, false)]
    public void ConditionNineImmuneColdCancelsAnyPendingEffectOnlyForCold(
        DamageElement element,
        bool cancelled)
    {
        // effhndlr.pas:1941-1944: with elementMask bit $02 it runs
        // NullifyAttack(0), which cancels whichever effect is pending.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var target = Combatant(2, CombatSide.Enemy, new(2, 1));
        target.Character.AddEffect(
            new(KnownEffectIds.ImmuneCold, 0, 1, 0));

        var result = new CombatEffectApplicationConditionService(
            new FixedRandom(100))
            .Apply(
                target.Character,
                caster.Character,
                new SpellDefinition(new(0), 0),
                KnownEffectIds.Slowed,
                1,
                element,
                out _);

        Assert.Equal(
            cancelled ? null : KnownEffectIds.Slowed,
            result);
    }

    [Fact]
    public void ConditionOnePreservesBlinkThenInvisibilityOrder()
    {
        var (session, target) = Encounter();
        target.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            0,
            1,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.Blinking,
            0,
            1,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, target, 1);

        Assert.Equal(
            [KnownEffectIds.Blinking, KnownEffectIds.Invisibility],
            result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Theory]
    [InlineData(50, DamageElement.Fire, DamageElement.Cold)]
    [InlineData(54, DamageElement.Cold, DamageElement.Fire)]
    public void ConditionTwentyDoublesVulnerabilityDamageOnceWithByteWrap(
        byte effectId,
        DamageElement element,
        DamageElement oppositeElement)
    {
        // effhndlr.pas:1308-1321 doubles currentDamage through its Byte type.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(EffectId.FromChampions(effectId), 0, 1, 0));
        combatant.Character.AddEffect(new(EffectId.FromChampions(effectId), 0, 2, 0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, 20);
        var failedSave =
            new ElementVulnerabilityService().Apply(
                combatant.Character,
                200,
                element,
                false);
        var saved = new ElementVulnerabilityService().Apply(
            combatant.Character,
            200,
            element,
            true);

        Assert.Single(result.Applied);
        Assert.Equal(144, failedSave);
        Assert.Equal(200, saved);
        Assert.Equal(
            200,
            new ElementVulnerabilityService().Apply(
                combatant.Character,
                200,
                oppositeElement,
                false));
    }

    [Fact]
    public void ConditionEighteenAppliesHasteBeforeSlowAndAgesOnce()
    {
        // fxengine.pas:459-461 calls Haste 39 before Slow 42.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Slowed,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Hasted,
            0,
            0,
            0));
        combatant.Character.Identity.Age = 10;

        var dispatch = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, 18);
        var rate =
            session.Effects.AdjustAttackRate(combatant, 160);
        var repeated =
            session.Effects.AdjustAttackRate(combatant, 160);

        Assert.Equal(
            [KnownEffectIds.Hasted, KnownEffectIds.Slowed],
            dispatch.Applied);
        Assert.Equal(32, rate);
        Assert.Equal(32, repeated);
        Assert.Equal(11, combatant.Character.Identity.Age);
        Assert.Equal(0x10, combatant.Character.Effects
            .Single(effect =>
                effect.Id == KnownEffectIds.Hasted).Strength);
    }

    [Fact]
    public void ConditionTwentyOneRunsAwayOnConfusionRollOneThroughTen()
    {
        // effhndlr.pas:1071-1082 removes Confusion and adds ten-minute Fear.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));

        var result = new CombatEffectConditionService(
            new SequenceRandom(10, 1))
            .Dispatch(session, combatant, 21);

        Assert.Equal(
            [KnownEffectIds.Confusion],
            result.Applied);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Confusion));
        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Equal(10, Assert.Single(
            combatant.Character.Effects,
            effect => effect.Id == KnownEffectIds.Fear).Duration);
        Assert.True(combatant.Panicked);
        Assert.Null(combatant.Target);
        Assert.Equal(1, combatant.Character.Runtime.QuickFight);
        Assert.Equal(0xb3, combatant.Character.Identity.Npc);
    }

    [Theory]
    [InlineData(1, "runs away")]
    [InlineData(11, "is confused")]
    [InlineData(81, "is enraged")]
    public void ConditionTwentyOneRecordsTheSourceMessage(
        int roll,
        string text)
    {
        // effhndlr.pas:1081, 1085-1086, 1095-1096: PrintNameStringAnim then
        // ClearMessageWindow (AddEffectWithMessage for 'runs away',
        // fxengine.pas:1051-1052).
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));
        session.TakeEvents();

        new CombatEffectConditionService(
            new SequenceRandom(roll, 1))
            .Dispatch(session, combatant, 21);

        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatEffectMessageEvent message &&
                message.Text == text &&
                message.Creature == combatant.Character.Identity.Id);
    }

    [Fact]
    public void ConditionTwentyOneBerserkRollRecordsGoesBerserk()
    {
        // effhndlr.pas:1090-1092 AddEffectWithMessage(77, 1, hostile, 1, 1,
        // 0, 'goes berserk') before CallEffectHandler(77).
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));
        session.TakeEvents();

        new CombatEffectConditionService(
            new SequenceRandom(61, 1))
            .Dispatch(session, combatant, 21);

        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Berserk));
        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatEffectMessageEvent
            {
                Text: "goes berserk",
            });
    }

    [Theory]
    [InlineData(11)]
    [InlineData(60)]
    public void ConditionTwentyOneEndsActionsWithoutAddingHelpless(
        int roll)
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));
        combatant.Movement = 10;
        combatant.Initiative = 5;

        new CombatEffectConditionService(
            new SequenceRandom(roll, 1))
            .Dispatch(session, combatant, 21);

        Assert.Equal(0, combatant.Movement);
        Assert.Equal(0, combatant.Initiative);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Helpless));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.Confusion));
    }

    [Fact]
    public void ConditionTwentyOneAddsBerserkOnRollSixtyOneThroughEighty()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));

        new CombatEffectConditionService(
            new SequenceRandom(80, 1))
            .Dispatch(session, combatant, 21);

        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.Confusion));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.Berserk));
        Assert.Equal(1, combatant.Character.Runtime.QuickFight);
        Assert.Equal(0xb3, combatant.Character.Identity.Npc);
    }

    [Fact]
    public void ConditionTwentyOneSuccessfulSaveRemovesConfusion()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            5,
            1,
            0));

        new CombatEffectConditionService(
            new SequenceRandom(100, 20))
            .Dispatch(session, combatant, 21);

        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Confusion));
        Assert.Empty(combatant.Character.Effects);
    }

    [Theory]
    [InlineData(0x04, 6)]
    [InlineData(0, 10)]
    public void ConditionSixteenPenalizesGiantAttacker(
        byte attackerCharacterType,
        int expected)
    {
        // effhndlr.pas:1270-1275 subtracts 4 for attacker CharacterType bit $04.
        var defender = Combatant(
            1,
            CombatSide.Enemy,
            new(2, 1));
        var attacker = Combatant(
            2,
            CombatSide.Player,
            new(1, 1));
        attacker.Character.Identity.CharacterType =
            attackerCharacterType;
        defender.Character.AddEffect(new(
            KnownEffectIds.DwarfGiantDefense,
            0,
            1,
            0));

        var session = new CombatSession([defender, attacker], new FixedRandom(1));

        var roll = EffectTestRolls.Roll(session, EffectCondition.AttackRollDefender, defender, attacker, 10);

        Assert.Equal(expected, roll);
    }

    [Fact]
    public void ConditionSixteenUsesInvisibleBlinkAndDisplacedHandlers()
    {
        // effhndlr.pas:985-992,1116-1122,1887-1894.
        var defender = Combatant(
            1,
            CombatSide.Enemy,
            new(2, 1));
        var attacker = Combatant(
            2,
            CombatSide.Player,
            new(1, 1));
        defender.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            0,
            1,
            0));
        defender.Character.AddEffect(new(
            KnownEffectIds.Blinking,
            0,
            1,
            0));
        defender.Character.AddEffect(new(
            KnownEffectIds.Displaced,
            0,
            0,
            0));

        var session = new CombatSession([defender, attacker], new FixedRandom(1));

        var roll = EffectTestRolls.Roll(session, EffectCondition.AttackRollDefender, defender, attacker, 100);

        Assert.Equal(-1, roll);
        Assert.Equal(0x10, Assert.Single(
            defender.Character.Effects,
            effect =>
                effect.Id == KnownEffectIds.Displaced).Strength);
        attacker.Character.AddEffect(new(
            KnownEffectIds.DetectInvisibility,
            0,
            1,
            0));
        defender.Initiative = 1;
        Assert.Equal(
            10,
            EffectTestRolls.Roll(session, EffectCondition.AttackRollDefender, defender, attacker, 10));
        Assert.Equal(0x10, defender.Character.Effects
            .Single(effect =>
                effect.Id == KnownEffectIds.Displaced)
            .Strength);
    }

    [Fact]
    public void ConditionSeventeenAppliesBlessCurseAndCharmInSourceOrder()
    {
        // effhndlr.pas:752-765,835-853; fxengine.pas:455-456.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Charm,
            0,
            0,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Curse,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Bless,
            0,
            1,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, 17);
        var morale = session.Effects.AdjustMorale(combatant, 2);

        Assert.Equal(
            [
                KnownEffectIds.Bless,
                KnownEffectIds.Curse,
                KnownEffectIds.Charm,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(100, morale);
        Assert.Equal(0xb3, combatant.Character.Identity.Npc);
        Assert.Equal(1, combatant.Character.Runtime.QuickFight);
    }

    [Fact]
    public void ConditionSeventeenAppliesFirstNodeOnceAndClampsCurse()
    {
        // TriggerEffect selects the first effect node only, and Curse
        // clamps morale below five to zero.
        var (session, combatant) = Encounter();
        var character = combatant.Character;
        character.AddEffect(new(KnownEffectIds.Bless, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Bless, 0, 1, 0));
        character.AddEffect(new(KnownEffectIds.Curse, 0, 1, 0));

        var morale = session.Effects.AdjustMorale(combatant, 0);

        Assert.Equal(0, morale);
    }

    [Fact]
    public void ConditionTwentyFourFrightensThroughSharedHandler()
    {
        // fxengine.pas:471 triggers effect 82 for condition 24.
        var emitter = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        emitter.Character.AddEffect(new(
            KnownEffectIds.FrightenAllEnemies,
            0,
            1,
            0));
        var session = new CombatSession(
            [emitter, enemy],
            new FixedRandom(1));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, emitter, 24);

        Assert.Equal(
            [KnownEffectIds.FrightenAllEnemies],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.True(enemy.Character.HasEffect(KnownEffectIds.Fear));
    }

    [Fact]
    public void ConditionThirteenPreservesSourceOrder()
    {
        // fxengine.pas:424-428 triggers effects 68, 67, 13, 32, and 70.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(KnownEffectIds.CreateAcidPool, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Animated, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.ReviveAsMad, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.DisarmAttacker, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.ExplodeWhenDowned, 0, 1, 0));

        var result = new CombatEffectConditionService(
            new FixedRandom(3))
            .Dispatch(session, combatant, 13);

        Assert.Equal(
            [
                KnownEffectIds.ExplodeWhenDowned,
                KnownEffectIds.DisarmAttacker,
                KnownEffectIds.ReviveAsMad,
                KnownEffectIds.Animated,
                KnownEffectIds.CreateAcidPool,
            ],
            result.Encountered);
        Assert.Equal(result.Encountered, result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionThirteenQueuesAndRemovesFeeblemindedExplosion()
    {
        var (session, combatant) = Encounter();
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Character.AddEffect(new(
            KnownEffectIds.ExplodeWhenDowned,
            0,
            1,
            0));

        var result = session.ResolveHitPointZeroEffects(combatant);

        Assert.NotNull(result);
        Assert.Equal(
            CreatureStatus.Exploded,
            combatant.Character.Status);
        Assert.Equal(
            combatant.Character.Identity.Id,
            Assert.Single(session.ExplosionQueue));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.ExplodeWhenDowned));
    }

    [Fact]
    public void ConditionThirteenRevivesMadCreature()
    {
        var (session, combatant) = Encounter();
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Character.CurrentHitPoints = 0;
        combatant.Character.Spells.SetMemorized(0, new(SpellKind.ProtectionFromGoodCleric));
        combatant.Character.AddEffect(new(
            KnownEffectIds.ReviveAsMad,
            0,
            1,
            0));

        var result = session.ResolveHitPointZeroEffects(combatant);

        Assert.NotNull(result);
        Assert.Equal(CreatureStatus.Okay, combatant.Character.Status);
        Assert.True(combatant.IsInPlay);
        Assert.Equal(20, combatant.Character.CurrentHitPoints);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.ReviveAsMad));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.Animated));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.Immolate));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.CombatBonus));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.EndTransformation));
        Assert.True(combatant.Character.Spells.Memorized.All(
            spell => spell is null));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(32)]
    public void ConditionThirteenKeepsOccupiedLocationRevivalIncomplete(
        byte effectId)
    {
        // fxengine.pas:1084-1103: handlers set Okay/InPlay before
        // ReviveDeadCreature's occupied footprint check.
        var creature = Combatant(
            1,
            CombatSide.Enemy,
            new(1, 1));
        creature.Character.Appearance = new()
        {
            IconDimensions = 3,
        };
        var occupant = Combatant(
            2,
            CombatSide.Player,
            new(2, 1));
        var session = new CombatSession(
            [creature, occupant],
            new FixedRandom(1));
        session.Start();
        creature.Character.Status = CreatureStatus.Dead;
        creature.Character.InPlay = false;
        creature.Character.CurrentHitPoints = 0;
        creature.Character.AddEffect(new(
            EffectId.FromChampions(effectId),
            0,
            1,
            0));

        session.ResolveHitPointZeroEffects(creature);

        Assert.Equal(
            CreatureStatus.Okay,
            creature.Character.Status);
        Assert.True(creature.IsInPlay);
        Assert.Equal(0, creature.Character.CurrentHitPoints);
        Assert.True(creature.Character.HasEffect(EffectId.FromChampions(effectId)));
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.EndTransformation));
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.CancelDamage));
    }

    [Fact]
    public void ConditionThirteenTransformsAnimatedCreatureOnDeath()
    {
        var (session, combatant) = Encounter();
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Character.CurrentHitPoints = 0;
        combatant.Character.AddEffect(new(KnownEffectIds.Animated, 0, 1, 0));
        combatant.Character.AddEffect(new(new(EffectKind.BlindBreathOrBolt), 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Immolate, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.CombatBonus, 0, 1, 0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.EndTransformation,
            6,
            1,
            1));

        var result = session.ResolveHitPointZeroEffects(combatant);

        Assert.NotNull(result);
        Assert.Equal(CreatureStatus.Okay, combatant.Character.Status);
        Assert.True(combatant.IsInPlay);
        Assert.Equal(20, combatant.Character.CurrentHitPoints);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Animated));
        Assert.False(combatant.Character.HasEffect(new(EffectKind.BlindBreathOrBolt)));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.Immolate));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.CombatBonus));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.EndTransformation));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.CancelDamage));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.ExplodeOnRemoval));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.ZapNearbyEnemy));
    }

    [Fact]
    public void ConditionThirteenCreatesAcidPoolForDownCreature()
    {
        var (session, combatant) = Encounter();
        combatant.Character.Status = CreatureStatus.Dead;
        combatant.Character.InPlay = false;
        combatant.Character.CurrentHitPoints = 0;
        combatant.Character.AddEffect(new(
            KnownEffectIds.CreateAcidPool,
            0,
            1,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(4))
            .Dispatch(session, combatant, 13);

        Assert.Equal(
            [KnownEffectIds.CreateAcidPool],
            result.Applied);
        var removal = Assert.Single(
            combatant.Character.Effects,
            effect =>
                effect.Id == KnownEffectIds.RemoveAcidPool);
        Assert.Equal(4, removal.Duration);
        Assert.Equal(
            CombatTerrainKind.AcidPool,
            session.Terrain.GetTerrain(combatant.Position));
    }

    [Fact]
    public void ConditionEightAppliesAllHandlersInSourceOrder()
    {
        // fxengine.pas:408-410 orders effects 82, 89, and 56;
        // effhndlr.pas:1326,1839-1867,1887-1894 defines their state changes.
        var emitter = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        emitter.Character.AddEffect(new(
            KnownEffectIds.RenewInvisibility,
            0,
            1,
            0));
        emitter.Character.AddEffect(new(
            KnownEffectIds.Displaced,
            0,
            0x1f,
            0));
        emitter.Character.AddEffect(new(
            KnownEffectIds.FrightenAllEnemies,
            0,
            1,
            0));
        var session = new CombatSession(
            [emitter, enemy],
            new FixedRandom(1));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, emitter, 8);

        Assert.Equal(
            [
                KnownEffectIds.FrightenAllEnemies,
                KnownEffectIds.Displaced,
                KnownEffectIds.RenewInvisibility,
            ],
            result.Encountered);
        Assert.Equal(result.Encountered, result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(
            0x0f,
            Assert.Single(
                emitter.Character.Effects,
                effect =>
                    effect.Id == KnownEffectIds.Displaced).Strength);
        Assert.True(enemy.Character.HasEffect(KnownEffectIds.Fear));
        Assert.Contains(
            emitter.Character.Effects,
            effect =>
                effect.Id == KnownEffectIds.Invisibility &&
                effect.Duration == 1 &&
                effect.Strength == 12);
    }

    [Theory]
    [InlineData(92)]
    [InlineData(111)]
    [InlineData(119)]
    public void ConditionEightSkipsFrightenProtectionEffects(
        byte protectionId)
    {
        // effhndlr.pas:1846-1850 checks protection IDs 92, 111, and 119.
        var emitter = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        emitter.Character.AddEffect(new(
            KnownEffectIds.FrightenAllEnemies,
            0,
            1,
            0));
        enemy.Character.AddEffect(new(
            EffectId.FromChampions(protectionId),
            0,
            1,
            0));
        var session = new CombatSession(
            [emitter, enemy],
            new FixedRandom(1));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, emitter, 8);

        Assert.Equal(
            [KnownEffectIds.FrightenAllEnemies],
            result.Applied);
        Assert.Equal(
            protectionId == 111 ? 1 : 0,
            enemy.Character.Effects.Count(
                effect => effect.Id == KnownEffectIds.Fear));
        Assert.Equal(
            protectionId == 119 ? 1 : 0,
            enemy.Character.Effects.Count(
                effect =>
                    effect.Id ==
                    KnownEffectIds.AttackPenaltyOne));
        Assert.False(enemy.Panicked);
        Assert.Equal(0, enemy.Character.Runtime.QuickFight);
    }

    [Fact]
    public void ConditionEightWithNoOwnedEffectsReportsNoHandlers()
    {
        // fxengine.pas:408-410 calls TriggerEffect for each ID, which
        // performs no work when none of the three effects is present.
        var (session, combatant) = Encounter();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(session, combatant, 8);

        Assert.Empty(result.Encountered);
        Assert.Empty(result.Applied);
        Assert.Empty(result.Unsupported);
    }

    [Fact]
    public void ConditionSevenPreservesSourceOrderAndRunsSticksToSnakes()
    {
        // fxengine.pas:404-407: condition 7 triggers 51, 52, 53, 31, 3, 27
        // in that order; effect 3 runs EffSticksToSnakes
        // (effhndlr.pas:767-781).
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(new(EffectKind.Effect51), 0, 1, 0));
        combatant.Character.AddEffect(new(new(EffectKind.Snakes), 0, 1, 0));
        combatant.Character.AddEffect(new(new(EffectKind.Befuddled), 0, 1, 0));
        combatant.Movement = 10;

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                combatant,
                7);

        Assert.Equal(
            [new EffectId(EffectKind.Effect51), new(EffectKind.Snakes), new(EffectKind.Befuddled)],
            result.Encountered);
        Assert.Equal(
            [new EffectId(EffectKind.Effect51), new(EffectKind.Snakes), new(EffectKind.Befuddled)],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(0, combatant.Movement);
        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatEffectMessageEvent
            {
                Text: "is fighting with snakes",
            });
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void SilenceHandlerPrintsMessageOnlyWhileItemUseIsAllowed(
        bool itemUse,
        int messages)
    {
        // effhndlr.pas:918-921: 'is silenced' (color 10, pause) prints only
        // when itemUseAllowed is still nonzero.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(KnownEffectIds.Silence, 0, 1, 0));
        combatant.CanUseItem = itemUse;

        new CombatEffectConditionService(new FixedRandom(1))
            .Dispatch(session, combatant, 15);

        Assert.Equal(
            messages,
            session.TakeEvents().Count(evt => evt is
                CombatCreatureMessageEvent
                {
                    Text: "is silenced",
                    Pause: true,
                }));
        Assert.False(combatant.CanUseItem);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void FearRemovalClearsTurnedOnlyWhenTheNodeRunsItsHandler(
        byte onRemove,
        bool stillTurned)
    {
        // effhndlr.pas:2037-2046 EffFear acts only when removed, and
        // fxengine.pas:280-287 calls the handler only for an onRemove node.
        var (_, combatant) = Encounter();
        combatant.Panicked = true;

        CombatEffectLifecycleService.ApplyRemoval(
            combatant,
            new ActiveEffect(KnownEffectIds.Fear, 0, 0, onRemove));

        Assert.Equal(stillTurned, combatant.Panicked);
    }

    [Fact]
    public void SilenceRemovalAlsoPrintsMessageBecauseHandlerIgnoresRemoved()
    {
        // effhndlr.pas:916-922 never reads `removed`.
        var (session, combatant) = Encounter();
        combatant.CanUseItem = true;

        CombatEffectLifecycleService.ApplyRemoval(
            combatant,
            KnownEffectIds.Silence);

        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is silenced",
            });
        Assert.False(combatant.CanUseItem);
    }

    [Fact]
    public void SilenceDoesNotBlockCastingOrItemUseUntilItsHandlerRuns()
    {
        // combat.pas:340, combatai.pas:219 and 267 read only castOk and
        // itemUseAllowed, never effect 21. EffSilence (effhndlr.pas:916-922)
        // clears them when condition 15 runs it at the turn start.
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(KnownEffectIds.Silence, 0, 1, 0));
        combatant.CanCast = true;
        combatant.CanUseItem = true;

        Assert.True(CombatActionPolicy.CanCast(combatant));
        Assert.True(CombatActionPolicy.CanUseItem(combatant));

        new CombatEffectConditionService(new FixedRandom(1))
            .Dispatch(session, combatant, 15);

        Assert.False(CombatActionPolicy.CanCast(combatant));
        Assert.False(CombatActionPolicy.CanUseItem(combatant));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void CoughHandlerPrintsMessageOnlyWhileItemUseIsAllowed(
        bool itemUse,
        int messages)
    {
        // effhndlr.pas:1022-1024: 'is coughing' (color 10, pause) prints
        // only when itemUseAllowed is still nonzero; condition 15 runs the
        // handler at the turn start (fxengine.pas:450).
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(KnownEffectIds.Coughing, 0, 1, 0));
        combatant.CanUseItem = itemUse;

        new CombatEffectConditionService(new FixedRandom(1))
            .Dispatch(session, combatant, 15);

        Assert.Equal(
            messages,
            session.TakeEvents().Count(evt => evt is
                CombatCreatureMessageEvent
                {
                    Text: "is coughing",
                    Pause: true,
                }));
        Assert.False(combatant.CanUseItem);
    }

    [Fact]
    public void CoughRemovalAlsoPrintsMessageBecauseHandlerIgnoresRemoved()
    {
        // effhndlr.pas:1021-1032 never reads `removed`, and
        // fxengine.pas:285-286 calls the handler for an onRemove node.
        var (session, combatant) = Encounter();
        combatant.CanUseItem = true;

        CombatEffectLifecycleService.ApplyRemoval(
            combatant,
            KnownEffectIds.Coughing);

        Assert.Contains(
            session.TakeEvents(),
            evt => evt is CombatCreatureMessageEvent
            {
                Text: "is coughing",
                Pause: true,
            });
        Assert.False(combatant.CanUseItem);
    }

    [Fact]
    public void ConditionFifteenAppliesOwnedSilenceAndCoughingActions()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Silence,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Coughing,
            0,
            1,
            0));
        combatant.CanCast = true;
        combatant.CanUseItem = true;

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                combatant,
                15);

        Assert.Equal(
            [KnownEffectIds.Silence, KnownEffectIds.Coughing],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.False(combatant.CanCast);
        Assert.False(combatant.CanUseItem);
        // effhndlr.pas:1027-1031: armor class 0 is acCur 60, above 52, so
        // it drops by 2 to 58: armor class 2.
        Assert.Equal(2, combatant.Character.Runtime.RearArmorClass);
    }

    // effhndlr.pas:1026-1031: EffCoughing runs RecalcStats before the
    // drop, so running it again (condition 15) does not stack: armor
    // class 5 (acCur 55) becomes 7 (acCur 53) each time.
    [Fact]
    public void RepeatedCoughStartsFromRecalculatedArmorClass()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Coughing,
            0,
            1,
            0));
        combatant.StatsRecalculation = character =>
        {
            character.Runtime.FrontArmorClass = 3;
            character.Runtime.RearArmorClass = 5;
        };
        var service = new CombatEffectConditionService(new FixedRandom(1));

        service.Dispatch(session, combatant, 15);
        service.Dispatch(session, combatant, 15);

        // EH-3 (user, 2026-12-24): 2 worse front and rear each.
        Assert.Equal(5, combatant.Character.Runtime.FrontArmorClass);
        Assert.Equal(7, combatant.Character.Runtime.RearArmorClass);
        Assert.Equal(7, combatant.RearArmorClass);
    }

    [Fact]
    public void ConditionNineteenRenewsInvisibilityAndAppliesCharm()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.SpiritualHammer,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.RenewInvisibility,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Charm,
            0,
            0,
            0));

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                combatant,
                19);

        Assert.Equal(
            [
                KnownEffectIds.SpiritualHammer,
                KnownEffectIds.RenewInvisibility,
                KnownEffectIds.Charm,
            ],
            result.Encountered);
        Assert.Equal(
            [
                KnownEffectIds.SpiritualHammer,
                KnownEffectIds.RenewInvisibility,
                KnownEffectIds.Charm,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
        var hammer = Assert.Single(
            combatant.Character.Inventory);
        Assert.False(hammer.Equipped);
        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.Invisibility,
                1,
                12,
                0),
            combatant.Character.Effects.Single(
                effect =>
                    effect.Id ==
                    KnownEffectIds.Invisibility));
    }

    [Fact]
    public void ConditionFifteenRunsZapThenImmolateInSourceOrder()
    {
        var emitter = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        emitter.Character.AddEffect(new(
            KnownEffectIds.ZapNearbyEnemy,
            0,
            1,
            0));
        emitter.Character.AddEffect(new(
            KnownEffectIds.Immolate,
            0,
            1,
            0));
        var session = new CombatSession(
            [emitter, enemy],
            new FixedRandom(2));
        session.Start();
        emitter.Movement = 10;

        var result = new CombatEffectConditionService(
            new FixedRandom(2))
            .Dispatch(
                    session,
                    emitter,
                    15);

        Assert.Equal(
            [
                    KnownEffectIds.ZapNearbyEnemy,
                    KnownEffectIds.Immolate,
            ],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.Equal(4, enemy.Character.CurrentHitPoints);
        Assert.Equal(0, emitter.Movement);
    }

    [Fact]
    public void ConditionFifteenRunsDragonFearBeforeAdjacencyEffects()
    {
        var dragon = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(2, 1));
        dragon.Character.AddEffect(new(
            KnownEffectIds.DragonFear,
            0,
            1,
            0));
        var session = new CombatSession(
            [dragon, enemy],
            new FixedRandom(1));
        session.Start();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                dragon,
                15);

        Assert.Equal(
            [KnownEffectIds.DragonFear],
            result.Applied);
        Assert.Empty(result.Unsupported);
        Assert.True(enemy.Panicked);
        Assert.Null(enemy.Target);
        Assert.Equal(1, enemy.Character.Runtime.QuickFight);
        Assert.Equal(0xb3, enemy.Character.Identity.Npc);
        Assert.True(enemy.Character.HasEffect(
            KnownEffectIds.Fear));
    }

    [Theory]
    // effhndlr.pas:1717-1745: the side is the nearest creature's, xor 1.
    [InlineData(0, 0xb3, CombatSide.Enemy, 0)]
    [InlineData(0xb4, 0xb2, CombatSide.Enemy, 0)]
    [InlineData(0, 0xb3, CombatSide.Player, 1)]
    public void ConditionFifteenRunsBerserkNpcAndTargetBranches(
        byte npc,
        byte expectedNpc,
        CombatSide nearestSide,
        sbyte expectedHostile)
    {
        var combatant = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            nearestSide,
            new(2, 1));
        combatant.Character.Identity.SetNpc(npc);
        combatant.Character.AddEffect(new(
            KnownEffectIds.Berserk,
            0,
            1,
            0));
        var session = new CombatSession(
            [combatant, enemy],
            new FixedRandom(1));
        session.Start();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                combatant,
                15);

        Assert.Equal(
            [KnownEffectIds.Berserk],
            result.Applied);
        Assert.Equal(expectedNpc, combatant.Character.Identity.Npc);
        Assert.Equal(1, combatant.Character.Runtime.QuickFight);
        Assert.False(combatant.CanCast);
        Assert.Equal(
            enemy.Character.Identity.Id,
            combatant.TargetId);
        Assert.Equal(expectedHostile, combatant.Character.Runtime.Hostile);
    }

    [Fact]
    public void ConditionFifteenGatesRemovedOpposingCreature()
    {
        var creature = Combatant(
            1,
            CombatSide.Player,
            new(5, 5));
        creature.Character.CurrentHitPoints = 4;
        creature.Character.MaximumHitPoints = 10;
        creature.Character.AddEffect(new(
            KnownEffectIds.GateInDeadAllies,
            0,
            1,
            1));
        var removed = Combatant(
            2,
            CombatSide.Enemy,
            new(20, 20));
        removed.Character.Status =
            CreatureStatus.Removed;
        removed.Character.InPlay = false;
        var session = new CombatSession(
            [creature, removed],
            new FixedRandom(1));
        session.Start();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                creature,
                15);

        Assert.Equal(
            [KnownEffectIds.GateInDeadAllies],
            result.Applied);
        Assert.True(removed.IsInPlay);
        Assert.Equal(CreatureStatus.Okay, removed.Character.Status);
        Assert.Equal(
            removed.Character.MaximumHitPoints,
            removed.Character.CurrentHitPoints);
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.GateInDeadAllies));
    }

    [Fact]
    public void ConditionFifteenAppliesEvilStenchPenaltyToEmitter()
    {
        var emitter = Combatant(
            1,
            CombatSide.Player,
            new(5, 5));
        emitter.Character.AddEffect(new(
            KnownEffectIds.EvilStench,
            0,
            1,
            0));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(6, 5));
        var session = new CombatSession(
            [emitter, enemy],
            new FixedRandom(1));
        session.Start();

        var result = new CombatEffectConditionService(
            new FixedRandom(1))
            .Dispatch(
                session,
                emitter,
                15);

        Assert.Equal(
            [KnownEffectIds.EvilStench],
            result.Applied);
        Assert.True(emitter.Character.HasEffect(
            KnownEffectIds.AttackPenaltyTwo));
    }

    [Fact]
    public void EndRoundDispatchesConditionNineteen()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.RenewInvisibility,
            0,
            1,
            0));
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var condition = Assert.Single(
            session.EndRound().ConditionEffects!,
            result =>
                result.Character ==
                combatant.Character.Identity.Id);

        Assert.Equal(
            [KnownEffectIds.RenewInvisibility],
            condition.Applied);
    }

    [Fact]
    public void PrepareTurnRunsSevenFifteenAndTwentyOneInSourceOrder()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Coughing,
            0,
            1,
            0));
        combatant.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            0,
            1,
            0));
        combatant.Guarding = true;
        combatant.AttacksTaken = 2;
        combatant.AttackAngles = 3;
        session.BeginRound();

        var result = session.PrepareTurn(combatant);

        Assert.True(result.CanAct);
        Assert.Equal(
            [7, 15, 21],
            result.Conditions.Select(
                condition => (int)condition.Condition));
        Assert.False(combatant.Guarding);
        Assert.Equal(0, combatant.AttacksTaken);
        Assert.Equal(0, combatant.AttackAngles);
        Assert.Equal(
            KnownEffectIds.Confusion,
            Assert.Single(
                result.Conditions[2].Applied));
        Assert.Empty(result.Conditions[2].Unsupported);
    }

    [Fact]
    public void PrepareTurnStopsWhenConditionSevenEndsActions()
    {
        var (session, combatant) = Encounter();
        combatant.Character.AddEffect(new(
            KnownEffectIds.Helpless,
            0,
            1,
            0));
        session.BeginRound();

        var result = session.PrepareTurn(combatant);

        Assert.False(result.CanAct);
        Assert.Single(result.Conditions);
        Assert.Equal(
            KnownEffectIds.Helpless,
            Assert.Single(
                result.Conditions[0].Applied));
        Assert.Equal(0, combatant.Initiative);
    }

    [Fact]
    public void SourceConditionTableRejectsUnknownCondition()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CombatEffectConditionService
                .GetEffectIds(25));
    }

    private static (CombatSession Session, CombatantState Combatant)
        Encounter()
    {
        var combatant = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(1),
                    "Combatant",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            },
            CombatSide.Player,
            new(1, 1),
            true);
        var session = new CombatSession(
            [combatant],
            new FixedRandom(1));
        session.Start();
        return (session, combatant);
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position,
        sbyte alignment = 0,
        byte characterType = 0) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    alignment)
                {
                    CharacterType = characterType,
                },
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Appearance = new()
                {
                    IconDimensions = 1,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                values[index++ % values.Length],
                minimumInclusive,
                maximumInclusive);
    }
}
