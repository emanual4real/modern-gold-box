using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from fxengine.pas (DKK) TriggerEffectsWithCondition 331-514, TriggerEffect 272-309, CheckSpellResistance
// 311-329, RemoveEffect 237-270, AddEffectWithMessage 1065-1085 and RemoveEffectsHp0 732-742, and effhndlr.pas EffHelpless
// 669-675, EffBless 695-699, EffCharm 782-803.
public sealed class EffectEngineTests
{
    private static RoundCreature Creature(sbyte side, int x, params Effect[] effects)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Enabled = true;
            _w.Effects = effects;
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            X = x,
            Y = 5,
            IconSize = 1,
        };
    }

    private static FightAiServices Services(bool inCombat, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = inCombat }, null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
    }

    // cbtmap.pas:CreatureDowned (548-550): with no fight on, a member going out of play only sounds.
    [Fact]
    public void AMemberGoingDownOutsideAFightIsReportedForItsSound()
    {
        var member = Creature(0, 5);
        var services = Services(inCombat: false, member);
        var downed = 0;
        services.DownedOutsideFight = () => downed++;

        services.Effects.KillCreature(member, ModernGoldBox.Core.Characters.CreatureStatus.Dead);

        Assert.Equal(1, downed);
    }

    private static List<(byte Id, bool Removed, Effect? Node)> Record(EffectEngine engine, params byte[] ids)
    {
        var calls = new List<(byte, bool, Effect?)>();
        foreach (var id in ids)
        {
            var captured = id;
            engine.Register(id, (_, call) => calls.Add((captured, call.Removed, call.Node)));
        }

        return calls;
    }

    // fxengine.pas:282-301 walks partyHead, which in a fight holds the monsters too: a monster's Silence reaches its neighbor.
    [Theory]
    [InlineData(1, 11, 1)]
    [InlineData(0, 11, 1)]
    [InlineData(1, 12, 0)]
    public void AnAuraCarrierOnEitherSideReachesTheCreatureBesideIt(sbyte side, int carrierX, int calls)
    {
        var creature = Creature(0, 10);
        var carrier = Creature(side, carrierX, new Effect(21, 0, 0, 0));
        var engine = Services(true, creature, carrier).Effects;
        var called = Record(engine, 21);

        engine.TriggerEffect(creature, 21);

        Assert.Equal(calls, called.Count);
    }

    [Fact]
    public void ACreatureWithAnEffectOfTheConditionHasItsHandlerCalled()
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 0));
        creature.Initiative = 4;

        Services(true, creature).Effects.Trigger(7, creature);

        // TURN_START fires Helpless, whose handler ends the creature's actions.
        Assert.Equal(0, creature.Initiative);
    }

    // effhndlr.pas:1846 and 677-683: ENTANGLED is registered with EffEndActions, so an entangled creature loses its actions at turn start.
    [Fact]
    public void AnEntangledCreatureLosesItsActionsAtTurnStart()
    {
        var creature = Creature(1, 10, new Effect(6, 3, 0, 0));
        creature.Initiative = 4;

        Services(true, creature).Effects.Trigger(7, creature);

        Assert.Equal(0, creature.Initiative);
    }

    [Fact]
    public void AConditionFiresOnlyItsOwnEffectsInOrder()
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 0), new Effect(3, 3, 0, 0), new Effect(1, 3, 0, 0), new Effect(25, 3, 0, 0));
        var engine = Services(true, creature).Effects;
        var calls = Record(engine, 3, 27, 31, 57, 52, 53, 6, 1, 25);

        engine.Trigger(7, creature);

        // The turn-start list (3, 6, 27, 31, 57, 52, 53) in that order, the creature having 3 and 31.
        Assert.Equal([(byte)3, (byte)31], calls.Select(call => call.Id).ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(22)]
    [InlineData(23)]
    [InlineData(24)]
    [InlineData(40)]
    public void AConditionThatFiresNothingFiresNothing(int condition)
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 0), new Effect(25, 3, 0, 0), new Effect(35, 3, 0, 0));
        var engine = Services(true, creature).Effects;
        var calls = Record(engine, 31, 25, 35);

        engine.Trigger(condition, creature);

        Assert.Empty(calls);
    }

    [Theory]
    [InlineData(1, new byte[] { 25, 32, 37 })]
    [InlineData(8, new byte[] { 89 })]
    [InlineData(17, new byte[] { 1, 11 })]
    [InlineData(18, new byte[] { 9, 39, 42 })]
    [InlineData(19, new byte[] { 11, 23 })]
    [InlineData(21, new byte[] { 35 })]
    [InlineData(16, new byte[] { 25, 32, 37, 47, 89 })]
    public void TheTableListsTheSourcesEffects(int condition, byte[] expected)
    {
        var creature = Creature(1, 10, expected.Select(id => new Effect(id, 3, 0, 0)).ToArray());
        var engine = Services(true, creature).Effects;
        var calls = Record(engine, expected);

        engine.Trigger(condition, creature);

        Assert.Equal(expected, calls.Select(call => call.Id).ToArray());
    }

    [Fact]
    public void AnAuraIsFoundOnAPartyMemberOutsideCombat()
    {
        var carrier = Creature(0, 3, new Effect(21, 3, 9, 0));
        var other = Creature(1, 40);
        var engine = Services(false, carrier, other).Effects;
        var calls = Record(engine, 21);

        engine.TriggerEffect(other, 21);

        Assert.Equal(carrier.Character.Effects[0], Assert.Single(calls).Node);
    }

    [Fact]
    public void AnAuraInCombatNeedsTheCreatureWithinOneCell()
    {
        var carrier = Creature(0, 10, new Effect(21, 3, 9, 0));
        var near = Creature(1, 11);
        var far = Creature(1, 14);
        var engine = Services(true, carrier, near, far).Effects;
        var calls = Record(engine, 21);

        engine.TriggerEffect(far, 21);
        Assert.Empty(calls);
        engine.TriggerEffect(near, 21);
        Assert.Single(calls);
    }

    [Fact]
    public void PrayerReachesSixCells()
    {
        var carrier = Creature(0, 10, new Effect(49, 3, 0, 0));
        var inside = Creature(0, 16);
        var outside = Creature(0, 17);
        var engine = Services(true, carrier, inside, outside).Effects;
        var calls = Record(engine, 49);

        engine.TriggerEffect(outside, 49);
        Assert.Empty(calls);
        engine.TriggerEffect(inside, 49);
        Assert.Single(calls);
    }

    [Fact]
    public void AnEffectThatIsNotAnAuraIsNotBorrowedFromThePartyAndOnesOwnComesFirst()
    {
        var carrier = Creature(0, 10, new Effect(31, 3, 0, 0), new Effect(21, 3, 1, 0));
        var other = Creature(1, 11, new Effect(21, 3, 2, 0));
        var engine = Services(false, carrier, other).Effects;
        var calls = Record(engine, 31, 21);

        engine.TriggerEffect(other, 31);
        Assert.Empty(calls);
        engine.TriggerEffect(other, 21);

        Assert.Equal(2, Assert.Single(calls).Node!.Strength);
    }

    [Fact]
    public void SpellResistanceZeroesTheDamageAndTheEffectOfAMagicalAttack()
    {
        var creature = Creature(1, 10);
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.SpellResistance = 100; }); });
        var engine = Services(true, creature).Effects;
        engine.State.CurrentEffectId = 5;
        engine.State.ElementMask = 0x08;
        engine.State.CurrentDamage = 9;

        engine.Trigger(9, creature);

        Assert.Equal(0, engine.State.CurrentEffectId);
        Assert.Equal(0, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(91)]
    [InlineData(82)]
    public void SpellResistanceKeepsEffects91And82(byte effect)
    {
        var creature = Creature(1, 10);
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.SpellResistance = 100; }); });
        var engine = Services(true, creature).Effects;
        engine.State.CurrentEffectId = effect;
        engine.State.CurrentDamage = 9;
        engine.State.ElementMask = 0x08;

        engine.Trigger(6, creature);

        Assert.Equal(effect, engine.State.CurrentEffectId);
        Assert.Equal(0, engine.State.CurrentDamage);
    }

    [Fact]
    public void SpellResistanceSkipsADamagingAttackThatIsNotMagical()
    {
        var creature = Creature(1, 10);
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.SpellResistance = 100; }); });
        var engine = Services(true, creature).Effects;
        engine.State.CurrentEffectId = 5;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(9, engine.State.CurrentDamage);
        Assert.Equal(5, engine.State.CurrentEffectId);
    }

    [Fact]
    public void AnEffectAddedIsRefusedWhenAHandlerZeroesTheCurrentEffect()
    {
        var creature = Creature(1, 10, new Effect(99, 3, 0, 0));
        var engine = Services(true, creature).Effects;
        engine.Register(99, (e, _) => e.State.CurrentEffectId = 0);

        Assert.False(engine.AddEffectWithMessage(creature, 30, 3, 255, false, false, false));
        Assert.DoesNotContain(creature.Character.Effects, effect => effect.Id == 30);
    }

    [Fact]
    public void AnEffectThatMustBeSavedAgainstIsRefusedAfterASave()
    {
        var creature = Creature(1, 10);
        var engine = Services(true, creature).Effects;

        Assert.False(engine.AddEffectWithMessage(creature, 30, 3, 255, false, saveNegates: true, saved: true));
        Assert.True(engine.AddEffectWithMessage(creature, 30, 3, 255, false, saveNegates: true, saved: false));
        Assert.True(engine.AddEffectWithMessage(creature, 31, 3, 255, false, saveNegates: false, saved: true));
    }

    [Fact]
    public void AddingAnEffectReplacesACopyThatLastsButNotOneThatDoesNot()
    {
        var creature = Creature(1, 10, new Effect(30, 5, 1, 0), new Effect(31, 0, 1, 0));
        var engine = Services(true, creature).Effects;

        engine.AddEffectWithMessage(creature, 30, 2, 9, false, false, false);
        engine.AddEffectWithMessage(creature, 31, 2, 9, false, false, false);

        Assert.Equal([(byte)31, (byte)30, (byte)31], creature.Character.Effects.Select(effect => effect.Id).ToArray());
        Assert.Equal(2, creature.Character.Effects[1].Duration);
    }

    [Fact]
    public void RemovingAnEffectRunsItsHandlerOnlyWhenItAsksFor()
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 1), new Effect(30, 3, 0, 0));
        var engine = Services(true, creature).Effects;
        var calls = Record(engine, 31, 30);

        engine.RemoveEffect(creature, 31);
        engine.RemoveEffect(creature, 30);
        engine.RemoveEffect(creature, 30);

        Assert.Equal([((byte)31, true)], calls.Select(call => (call.Id, call.Removed)).ToArray());
        Assert.Empty(creature.Character.Effects);
    }

    [Fact]
    public void BlessAddsFiveToTheMoraleAndOneToTheAttackRoll()
    {
        var creature = Creature(1, 10, new Effect(1, 3, 0, 0));
        var services = Services(true, creature);

        var morale = services.AdjustMorale(creature, 40);

        Assert.Equal(45, morale);
        Assert.Equal(1, services.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void AMoraleWithNoEffectsIsAsItWas()
    {
        var creature = Creature(1, 10);

        Assert.Equal(40, Services(true, creature).AdjustMorale(creature, 40));
    }

    [Fact]
    public void CharmChangesSidesOnceAndPutsTheMoraleAt100()
    {
        var creature = Creature(1, 10, new Effect(11, 3, 0, 0));
        creature.Target = Creature(0, 11);
        var services = Services(true, creature);

        Assert.Equal(100, services.AdjustMorale(creature, 40));
        var effect = Assert.Single(creature.Character.Effects);

        Assert.Equal(0, creature.Character.Combat.Side);
        Assert.Equal(1, creature.Character.Combat.QuickFight);
        Assert.Equal(0xB3, creature.Character.Identity.Npc);
        Assert.Equal(0x20 + 0x40, effect.Strength);
        Assert.Null(creature.Target);

        // A second look finds it taken hold: nothing changes.
        services.AdjustMorale(creature, 40);
        Assert.Equal(0x60, Assert.Single(creature.Character.Effects).Strength);
    }

    [Fact]
    public void WhenCharmEndsTheCreatureGoesBackToItsSide()
    {
        var creature = Creature(1, 10, new Effect(11, 3, 0, 1));
        var services = Services(true, creature);
        services.AdjustMorale(creature, 40);

        services.Effects.RemoveEffect(creature, 11);

        Assert.Equal(1, creature.Character.Combat.Side);
        Assert.Equal(0, creature.Character.Identity.Npc);
        Assert.Equal(0, creature.Character.Combat.QuickFight);
        Assert.Empty(creature.Character.Effects);
    }

    [Fact]
    public void AVetoingEffectOnTheTargetRefusesIt()
    {
        var attacker = Creature(1, 10);
        var target = Creature(0, 11, new Effect(25, 3, 0, 0));
        var services = Services(true, attacker, target);
        RoundCreature? seenAs = null;
        services.Effects.Register(25, (engine, _) =>
        {
            engine.State.TargetRefused = true;
            seenAs = engine.State.CurrentCreature;
        });

        Assert.False(services.CanTarget(attacker, target));
        Assert.Same(attacker, seenAs);
        Assert.Null(services.Effects.State.CurrentCreature);
    }

    [Fact]
    public void ATargetWithNoVetoingEffectCanBeTargeted()
    {
        var attacker = Creature(1, 10);
        var target = Creature(0, 11);

        Assert.True(Services(true, attacker, target).CanTarget(attacker, target));
    }

    [Fact]
    public void AMonsterSpecialFiresTheMonstersGazeAndBreath()
    {
        var monster = Creature(1, 10, new Effect(81, 3, 0, 0), new Effect(85, 3, 0, 0), new Effect(31, 3, 0, 0));
        var services = Services(true, monster);
        var calls = Record(services.Effects, 81, 85, 31);

        services.TriggerMonsterSpecial(monster);

        Assert.Equal([(byte)81, (byte)85], calls.Select(call => call.Id).ToArray());
    }

    [Fact]
    public void KillingACreatureRunsTheRemovalHandlersOfTheEffectsThatEndAtZero()
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 1), new Effect(40, 3, 0, 0));
        var engine = Services(true, creature).Effects;
        var calls = Record(engine, 31);

        engine.KillCreature(creature, CreatureStatus.Dead);
        engine.KillCreature(creature, CreatureStatus.Unconscious);

        Assert.Equal([((byte)31, true)], calls.Select(call => (call.Id, call.Removed)).ToArray());
        Assert.Equal(CreatureStatus.Dead, creature.Character.Status);
        Assert.Equal([(byte)40], creature.Character.Effects.Select(effect => effect.Id).ToArray());
    }

    // effhndlr.pas EffInvisible 915-923, EffInvisibleByFlag 966-974, EffBlinking 1042-1048.
    private static RoundCreature WithIdentity(RoundCreature creature, byte typeFlags)
    {
        creature.Character = creature.Character.With(_w => { _w.Identity = creature.Character.Identity.With(_w => { _w.TypeFlags = typeFlags; }); });
        return creature;
    }

    [Fact]
    public void AnInvisibleTargetCannotBeTargetedAndCostsFourOnTheAttackRoll()
    {
        var attacker = Creature(1, 10);
        var target = Creature(0, 11, new Effect(25, 3, 0, 0));
        var services = Services(true, attacker, target);
        services.Effects.Combat.CurrentAttackRoll = 10;

        Assert.False(services.CanTarget(attacker, target));
        Assert.Equal(6, services.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void AnAttackerThatSeesInvisibleCanTargetAnInvisibleCreature()
    {
        var attacker = Creature(1, 10, new Effect(24, 3, 0, 0));
        var target = Creature(0, 11, new Effect(25, 3, 0, 0));
        var services = Services(true, attacker, target);
        services.Effects.Combat.CurrentAttackRoll = 10;

        Assert.True(services.CanTarget(attacker, target));
        Assert.Equal(10, services.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void InvisibilityAsksTheCurrentCharacterWhoIsTheAttackerWhileItAttacks()
    {
        var attacker = Creature(1, 10, new Effect(24, 3, 0, 0));
        var other = Creature(1, 12);
        var target = Creature(0, 11, new Effect(25, 3, 0, 0));
        var services = Services(true, attacker, other, target);
        var attack = (IAttackServices)services;

        var saved = attack.SetCurrentCreature(attacker);
        services.Effects.State.TargetRefused = false;
        services.Effects.Trigger(16, target);
        var refusedWhileAttacking = services.Effects.State.TargetRefused;
        attack.SetCurrentCreature(saved);

        Assert.False(refusedWhileAttacking);
        Assert.Null(services.Effects.State.CurrentCreature);
        attack.SetCurrentCreature(other);
        services.Effects.Trigger(16, target);
        Assert.True(services.Effects.State.TargetRefused);
    }

    [Fact]
    public void InvisibilityDoesNothingWhenItIsRemovedOrNobodyIsActing()
    {
        var target = Creature(0, 11, new Effect(25, 3, 0, 1));
        var services = Services(true, target);
        services.Effects.Combat.CurrentAttackRoll = 10;

        services.Effects.RemoveEffect(target, 25);

        Assert.False(services.Effects.State.TargetRefused);
        Assert.Equal(10, services.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void ACreatureWithTheInvisibleFlagCannotBeTargeted()
    {
        var attacker = Creature(1, 10);
        var flagged = WithIdentity(Creature(0, 11, new Effect(32, 3, 0, 0)), 0x40);
        var plain = WithIdentity(Creature(0, 12, new Effect(32, 3, 0, 0)), 0x3F);
        var services = Services(true, attacker, flagged, plain);
        services.Effects.Combat.CurrentAttackRoll = 10;

        Assert.False(services.CanTarget(attacker, flagged));
        Assert.Equal(6, services.Effects.Combat.CurrentAttackRoll);
        Assert.True(services.CanTarget(attacker, plain));
    }

    [Fact]
    public void TheInvisibleFlagAsksTheTargetNotTheAttackerWhetherItSeesInvisible()
    {
        // SOURCE DEFECT kept (effhndlr.pas:970): the target's own SEE_INVISIBLE lifts it; the attacker's does not.
        var seeingAttacker = Creature(1, 10, new Effect(24, 3, 0, 0));
        var target = WithIdentity(Creature(0, 11, new Effect(32, 3, 0, 0)), 0x40);
        var seeingTarget = WithIdentity(Creature(0, 12, new Effect(32, 3, 0, 0), new Effect(24, 3, 0, 0)), 0x40);
        var services = Services(true, seeingAttacker, target, seeingTarget);

        Assert.False(services.CanTarget(seeingAttacker, target));
        Assert.True(services.CanTarget(seeingAttacker, seeingTarget));
    }

    [Fact]
    public void ABlinkingCreatureThatHasActedCannotBeTargetedAndAnyAttackRollsMinusOne()
    {
        var attacker = Creature(1, 10);
        var target = Creature(0, 11, new Effect(37, 3, 0, 0));
        var services = Services(true, attacker, target);
        services.Effects.Combat.CurrentAttackRoll = 10;
        target.Initiative = 0;

        Assert.False(services.CanTarget(attacker, target));
        Assert.Equal(-1, services.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void ABlinkingCreatureWithInitiativeLeftOrOutsideCombatCanBeTargeted()
    {
        var attacker = Creature(1, 10);
        var target = Creature(0, 11, new Effect(37, 3, 0, 0));
        target.Initiative = 3;
        Assert.True(Services(true, attacker, target).CanTarget(attacker, target));

        target.Initiative = 0;
        var outside = Services(false, attacker, target);
        outside.Effects.Combat.CurrentAttackRoll = 10;
        Assert.True(outside.CanTarget(attacker, target));
        Assert.Equal(10, outside.Effects.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void TheLoopMakesTheActingCreatureTheCurrentCharacter()
    {
        var creature = Creature(1, 10);
        var fight = Services(true, creature);
        var loop = new FightServices([creature], fight, fight.Effects.Combat, new CombatAi(fight, new CombatRollsTests.Scripted([1])),
            new ZoneClock(new ScriptMemory()), new ManualHook());

        loop.BeginTurn(creature);

        Assert.Same(creature, fight.Effects.State.CurrentCreature);
    }

    private sealed class AskedControl : IManualControl
    {
        public List<RoundCreature> Asked { get; } = [];

        public IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions)
        {
            Asked.Add(creature);
            yield break;
        }
    }

    // combatai.pas:501-532: the space bar pressed while the computer played gives the party back, so the next member's turn is the player's.
    [Fact]
    public void ASpaceBarTakenBetweenTurnsGivesTheNextMemberToThePlayer()
    {
        var knight = Creature(0, 10);
        knight.Character.Combat.QuickFight = 1;
        var fight = Services(true, knight);
        var control = new AskedControl();
        var hook = new ManualHook { Control = control };
        var loop = new CombatLoop([knight], fight.Effects.Combat, new FightServices([knight], fight, fight.Effects.Combat,
            new CombatAi(fight, new CombatRollsTests.Scripted([1])), new ZoneClock(new ScriptMemory()), hook), new CombatRollsTests.Scripted([1]));
        hook.Actions = new ManualActions(fight, loop, [knight]);
        ICombatLoopServices services = new FightServices([knight], fight, fight.Effects.Combat,
            new CombatAi(fight, new CombatRollsTests.Scripted([1])), new ZoneClock(new ScriptMemory()), hook);
        fight.Effects.Combat.ReleaseRequested = true;

        Assert.Empty(services.ActSteps(knight).ToArray());

        Assert.Equal([knight], control.Asked);
        Assert.Equal(0, knight.Character.Combat.QuickFight);
        Assert.False(fight.Effects.Combat.ReleaseRequested);
    }

    private static FightServices Loop(params RoundCreature[] creatures)
    {
        var fight = Services(true, creatures);
        return new FightServices(creatures, fight, fight.Effects.Combat, new CombatAi(fight, new CombatRollsTests.Scripted([1])),
            new ZoneClock(new ScriptMemory()), new ManualHook());
    }

    // cbtacts.pas:1342-1361: the hostiles' hit points as a percentage in steps of five; the party does not count.
    [Fact]
    public void TheHostileHitPointPercentCountsOnlyTheEnemySide()
    {
        var party = Creature(0, 10);
        var enemy = Creature(1, 11);
        enemy.Character = enemy.Character.With(_w => { _w.HitPoints = enemy.Character.HitPoints.With(_w => { _w.Current = 3; _w.Maximum = 10; }); });
        var fight = Services(true, party, enemy);
        var loop = new FightServices([party, enemy], fight, fight.Effects.Combat, new CombatAi(fight, new CombatRollsTests.Scripted([1])),
            new ZoneClock(new ScriptMemory()), new ManualHook());

        loop.UpdateHostileHpPercent();

        Assert.Equal(30, fight.Effects.Combat.HostileHpPercent);
    }

    // cbtacts.pas:565-598: with no MOVE_ATTACK_RATE effect the rate comes back as it went in.
    [Fact]
    public void TheAttackRateIsKeptWhenNoEffectChangesIt()
    {
        var creature = Creature(1, 10);

        Assert.Equal(5, Loop(creature).AdjustMoveAttackRate(creature, 5));
    }

    // The attack roll and saving throw handlers of effhndlr.pas (DKK): EffBlind, EffCursed, EffProtEvil, EffResistCold,
    // EffResistFire, EffShield, EffBarkskin, EffPrayer, EffFireShieldHot/Cold, EffDisplaced, EffConSpellSave,
    // EffImmuneParalysisPoison, EffBlindedBySmoke, EffEvilStenchPenalty, EffDwarfHitBonus, EffDwarfDefenseBonus and
    // EffSetAttackDamage, and fxengine.pas RollSavingThrow 631-663 with its condition 12.
    private static (FightAiServices Services, EffectEngine Engine) Rig(params RoundCreature[] creatures)
    {
        var services = Services(true, creatures);
        return (services, services.Effects);
    }

    private static RoundCreature WithAlignment(RoundCreature creature, sbyte alignment)
    {
        creature.Character = creature.Character.With(_w => { _w.Identity = creature.Character.Identity.With(_w => { _w.Alignment = alignment; }); });
        return creature;
    }

    [Fact]
    public void BlindCostsFourOnTheRollTheArmorClassAndTheSave()
    {
        var creature = Creature(1, 10, new Effect(33, 3, 0, 0));
        var (_, engine) = Rig(creature);
        var front = creature.Character.Combat.FrontArmorClass;
        var rear = creature.Character.Combat.RearArmorClass;
        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentSaveRoll = 10;

        engine.Trigger(10, creature);
        engine.Trigger(12, creature);

        // Each condition costs 4 on the roll and the save; the armor class goes 4 worse each time (shown value up).
        Assert.Equal(2, engine.Combat.CurrentAttackRoll);
        Assert.Equal(2, engine.State.CurrentSaveRoll);
        Assert.Equal(front + 8, creature.Character.Combat.FrontArmorClass);
        Assert.Equal(rear + 8, creature.Character.Combat.RearArmorClass);
    }

    [Fact]
    public void CursedCostsFourOnTheRollAndTheSave()
    {
        var creature = Creature(1, 10, new Effect(36, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentSaveRoll = 10;

        engine.Trigger(10, creature);
        engine.Trigger(12, creature);

        Assert.Equal(2, engine.Combat.CurrentAttackRoll);
        Assert.Equal(2, engine.State.CurrentSaveRoll);
    }

    [Fact]
    public void ASmallerSaveThanTheTotalsWrapsAsAByteDoes()
    {
        var creature = Creature(1, 10, new Effect(36, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentSaveRoll = 2;

        engine.Trigger(12, creature);

        // SOURCE DEFECT kept (currentSaveRoll is a Byte): 2 - 4 wraps to 254.
        Assert.Equal(254, engine.State.CurrentSaveRoll);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(5, true)]
    [InlineData(8, true)]
    [InlineData(1, false)]
    public void ProtectionFromEvilActsAgainstEvilAlignments(sbyte alignment, bool acts)
    {
        var defender = Creature(0, 11, new Effect(8, 3, 0, 0));
        var attacker = WithAlignment(Creature(1, 10), alignment);
        var (_, engine) = Rig(attacker, defender);
        engine.State.CurrentCreature = attacker;
        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentSaveRoll = 10;

        engine.Trigger(12, defender);

        // The handler does both whatever the condition: 2 more on the save, 2 less on the attack roll.
        Assert.Equal(acts ? 12 : 10, engine.State.CurrentSaveRoll);
        Assert.Equal(acts ? 8 : 10, engine.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void ProtectionFromEvilCostsTheEvilAttackerTwoOnItsRoll()
    {
        var defender = Creature(0, 11, new Effect(8, 3, 0, 0));
        var attacker = WithAlignment(Creature(1, 10), 5);
        var (_, engine) = Rig(attacker, defender);
        engine.State.CurrentCreature = attacker;
        engine.Combat.CurrentAttackRoll = 10;

        // Condition 11 (DEFENDER_ARMOR_CLASS) is the one that lists effect 8 with a roll; the handler is the same everywhere.
        engine.Trigger(11, defender);

        Assert.Equal(8, engine.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void ResistColdHalvesColdDamageAndHelpsTheSaveButOnlyForCold()
    {
        var creature = Creature(1, 10, new Effect(10, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentDamage = 11;
        engine.State.CurrentSaveRoll = 10;

        engine.State.ElementMask = 0x01;
        engine.Trigger(12, creature);
        Assert.Equal((11, 10), (engine.State.CurrentDamage, engine.State.CurrentSaveRoll));

        engine.State.ElementMask = 0x02;
        engine.Trigger(12, creature);
        Assert.Equal((5, 13), (engine.State.CurrentDamage, engine.State.CurrentSaveRoll));
    }

    [Fact]
    public void ResistFireHalvesFireDamageAndHelpsTheSaveUnlessItIsBeingRemoved()
    {
        var creature = Creature(1, 10, new Effect(20, 3, 0, 1));
        var (_, engine) = Rig(creature);
        engine.State.CurrentDamage = 11;
        engine.State.CurrentSaveRoll = 10;
        engine.State.ElementMask = 0x01;

        engine.Trigger(12, creature);
        Assert.Equal((5, 13), (engine.State.CurrentDamage, engine.State.CurrentSaveRoll));

        engine.RemoveEffect(creature, 20);
        Assert.Equal((5, 13), (engine.State.CurrentDamage, engine.State.CurrentSaveRoll));
    }

    [Fact]
    public void ShieldMakesArmorClassThreeAtBestAddsOneToTheSaveAndStopsMagicMissile()
    {
        var creature = Creature(1, 10, new Effect(17, 3, 0, 0));
        var (_, engine) = Rig(creature);
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.FrontArmorClass = 8; }); });
        engine.State.CurrentSaveRoll = 10;
        engine.State.CurrentDamage = 9;
        engine.State.CurrentSpellIndex = 15;

        engine.Trigger(12, creature);

        Assert.Equal(3, creature.Character.Combat.FrontArmorClass);
        Assert.Equal(11, engine.State.CurrentSaveRoll);
        Assert.Equal(0, engine.State.CurrentDamage);

        // A better armor class is left alone.
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.FrontArmorClass = 1; }); });
        engine.Trigger(12, creature);
        Assert.Equal(1, creature.Character.Combat.FrontArmorClass);
    }

    [Fact]
    public void BarkskinImprovesBothArmorClassesAndTheSaveUnlessTheSpellSavesAgainstType4()
    {
        var creature = Creature(1, 10, new Effect(48, 3, 0, 0));
        var (_, engine) = Rig(creature);
        creature.Character = creature.Character.With(_w => {
            _w.Combat = creature.Character.Combat.With(_w => { _w.FrontArmorClass = 5; _w.RearArmorClass = 7; });
         });
        engine.State.CurrentSaveRoll = 10;

        engine.Trigger(12, creature);

        Assert.Equal((4, 6), (creature.Character.Combat.FrontArmorClass, creature.Character.Combat.RearArmorClass));
        Assert.Equal(11, engine.State.CurrentSaveRoll);
    }

    [Fact]
    public void PrayerHelpsTheCastersSideAndHurtsTheOther()
    {
        // Bit $10 of the strength is the caster's side.
        var friend = Creature(1, 10, new Effect(49, 3, 0x10, 0));
        var foe = Creature(0, 11, new Effect(49, 3, 0x10, 0));
        var (_, engine) = Rig(friend, foe);

        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentSaveRoll = 10;
        engine.Trigger(10, friend);
        engine.Trigger(12, friend);
        // The handler improves both rolls whatever the condition, and both conditions list it: 2 each.
        Assert.Equal((12, 12), (engine.Combat.CurrentAttackRoll, engine.State.CurrentSaveRoll));

        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentSaveRoll = 10;
        engine.Trigger(10, foe);
        engine.Trigger(12, foe);
        Assert.Equal((8, 8), (engine.Combat.CurrentAttackRoll, engine.State.CurrentSaveRoll));
    }

    [Fact]
    public void FireShieldHotDoublesFireDamageAfterAFailedSave()
    {
        var creature = Creature(1, 10, new Effect(50, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentDamage = 6;
        engine.State.CurrentSaveRoll = 10;

        engine.State.ElementMask = 0x02;
        engine.Trigger(12, creature);
        Assert.Equal(12, engine.State.CurrentSaveRoll);

        engine.State.ElementMask = 0x01;
        engine.State.CurrentSaveResult = true;
        engine.Trigger(20, creature);
        Assert.Equal(6, engine.State.CurrentDamage);
        engine.State.CurrentSaveResult = false;
        engine.Trigger(20, creature);
        Assert.Equal(12, engine.State.CurrentDamage);
    }

    [Fact]
    public void FireShieldColdDoublesColdDamageUnlessTheGameWasSaved()
    {
        // SOURCE DEFECT kept: the flag is recentlySaved, the game-saved flag.
        var creature = Creature(1, 10, new Effect(54, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentDamage = 6;
        engine.State.ElementMask = 0x02;

        engine.Trigger(20, creature);
        Assert.Equal(12, engine.State.CurrentDamage);
        engine.State.RecentlySaved = true;
        engine.Trigger(20, creature);
        Assert.Equal(12, engine.State.CurrentDamage);

        engine.State.ElementMask = 0x01;
        engine.State.CurrentSaveRoll = 10;
        engine.Trigger(12, creature);
        Assert.Equal(12, engine.State.CurrentSaveRoll);
    }

    [Fact]
    public void TheMagicCloakMakesTheFirstAttackMissOnce()
    {
        var creature = Creature(1, 10, new Effect(89, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.Combat.RoundNumber = 1;
        engine.Combat.CurrentAttackRoll = 12;

        engine.Trigger(16, creature);
        Assert.Equal(-1, engine.Combat.CurrentAttackRoll);
        Assert.Equal(0x10, creature.Character.Effects[0].Strength);

        engine.Combat.CurrentAttackRoll = 12;
        engine.Trigger(16, creature);
        Assert.Equal(12, engine.Combat.CurrentAttackRoll);

        // At the start of a fight (round 0, roll 0) the cloak is readied again.
        engine.Combat.RoundNumber = 0;
        engine.Combat.CurrentAttackRoll = 0;
        engine.Trigger(16, creature);
        Assert.Equal(0, creature.Character.Effects[0].Strength);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    [InlineData(6, 1)]
    [InlineData(7, 2)]
    [InlineData(10, 2)]
    [InlineData(11, 3)]
    [InlineData(13, 3)]
    [InlineData(14, 4)]
    [InlineData(17, 4)]
    [InlineData(18, 5)]
    [InlineData(20, 5)]
    [InlineData(21, 0)]
    public void TheConstitutionBonusSavesByTable(byte constitution, int bonus)
    {
        var creature = Creature(1, 10, new Effect(94, 3, 0, 0));
        var abilities = creature.Character.Abilities.ToArray();
        abilities[4] = abilities[4].With(_w => { _w.Current = constitution; });
        creature.Character = creature.Character.With(_w => { _w.Abilities = abilities; });
        var (_, engine) = Rig(creature);
        engine.State.CurrentSaveRoll = 10;
        engine.State.CurrentSaveType = 4;

        engine.Trigger(12, creature);

        Assert.Equal(10 + bonus, engine.State.CurrentSaveRoll);
    }

    [Fact]
    public void TheConstitutionBonusDoesNotHelpASaveOfAnotherType()
    {
        var creature = Creature(1, 10, new Effect(94, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentSaveRoll = 10;
        engine.State.CurrentSaveType = 1;

        engine.Trigger(12, creature);

        Assert.Equal(10, engine.State.CurrentSaveRoll);
    }

    [Fact]
    public void ImmunityToPoisonAndHoldMakesTheSaveAgainstPoisonSureAndNullifiesThoseEffects()
    {
        var creature = Creature(1, 10, new Effect(99, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.State.CurrentSaveRoll = 3;
        engine.State.CurrentSaveType = 0;
        engine.Trigger(12, creature);
        Assert.Equal(100, engine.State.CurrentSaveRoll);

        engine.State.CurrentSaveType = 1;
        engine.State.CurrentSaveRoll = 3;
        engine.Trigger(12, creature);
        Assert.Equal(3, engine.State.CurrentSaveRoll);

        Assert.False(engine.AddEffectWithMessage(creature, 55, 3, 255, false, false, false));
        Assert.False(engine.AddEffectWithMessage(creature, 52, 3, 255, false, false, false));
        Assert.True(engine.AddEffectWithMessage(creature, 30, 3, 255, false, false, false));
    }

    [Fact]
    public void SmokeAndStenchCostTheAttackRoll()
    {
        var creature = Creature(1, 10, new Effect(108, 3, 0, 0), new Effect(118, 3, 0, 0));
        var (_, engine) = Rig(creature);
        engine.Combat.CurrentAttackRoll = 10;
        engine.State.CurrentDamage = 5;

        engine.Trigger(10, creature);

        Assert.Equal(6, engine.Combat.CurrentAttackRoll);
        Assert.Equal(3, engine.State.CurrentDamage);
    }

    [Fact]
    public void TheDwarvesBonusesAreAgainstTheirKinds()
    {
        var dwarf = Creature(1, 10, new Effect(26, 3, 0, 0));
        var giant = WithIdentity(Creature(0, 11), 0x80);
        var plain = Creature(0, 12);
        var (_, engine) = Rig(dwarf, giant, plain);

        engine.Combat.CurrentAttackRoll = 10;
        dwarf.Target = giant;
        engine.Trigger(10, dwarf);
        Assert.Equal(11, engine.Combat.CurrentAttackRoll);
        dwarf.Target = plain;
        engine.Trigger(10, dwarf);
        Assert.Equal(11, engine.Combat.CurrentAttackRoll);

        // The armor class bonus: an attacker of the giant kind ($04) loses 4.
        var defender = Creature(0, 13, new Effect(47, 3, 0, 0));
        var giantAttacker = WithIdentity(Creature(1, 14), 0x04);
        engine.State.CurrentCreature = giantAttacker;
        engine.Trigger(16, defender);
        Assert.Equal(7, engine.Combat.CurrentAttackRoll);
        engine.State.CurrentCreature = Creature(1, 15);
        engine.Trigger(16, defender);
        Assert.Equal(7, engine.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void AFixedDiceAttackRollsTheDiceAndTheThac0ForTheRange()
    {
        var creature = Creature(1, 10, new Effect(7, 3, 0, 0));
        var target = Creature(0, 11);
        var far = Creature(0, 20);
        creature.Character = creature.Character.With(_w => { _w.Combat = creature.Character.Combat.With(_w => { _w.BaseThac0 = 15; _w.AdjustedThac0 = 99; }); });
        var (_, engine) = Rig(creature, target, far);

        creature.Target = target;
        engine.Trigger(10, creature);
        // Adjacent: a d6 (the scripted 1) plus the strength adjustment plus 2; the THAC0 starts again at the base.
        Assert.Equal(3, engine.State.CurrentDamage);

        creature.Target = far;
        engine.Trigger(10, creature);
        Assert.Equal(2, engine.State.CurrentDamage);
        Assert.InRange(creature.Character.Combat.AdjustedThac0, 10, 20);
    }

    [Fact]
    public void ASavingThrowRunsTheEffectsOnItsTotal()
    {
        // fxengine.pas:631-663: a cursed creature's total is 4 lower, so a roll of 12 against a save of 10 plus the effect fails.
        var cursed = Creature(1, 10, new Effect(36, 3, 0, 0));
        var plain = Creature(1, 11);
        var services = new FightAiServices([cursed, plain], new CombatState(new CombatArena(
            Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray()), [], [], [], []) { InCombat = true },
            null, 0, 0, 0, new CombatRollsTests.Scripted([12]));

        Assert.True(services.RollSavingThrow(plain));
        Assert.True(services.Effects.State.CurrentSaveResult);
        Assert.False(services.RollSavingThrow(cursed));
        Assert.False(services.Effects.State.CurrentSaveResult);
        Assert.Equal(0, services.Effects.State.CurrentSaveType);
    }
}
