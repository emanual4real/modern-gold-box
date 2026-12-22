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
        return new RoundCreature(character with
        {
            Enabled = true,
            Effects = effects,
            Combat = character.Combat with { Side = side },
        })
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

    [Fact]
    public void ACreatureWithAnEffectOfTheConditionHasItsHandlerCalled()
    {
        var creature = Creature(1, 10, new Effect(31, 3, 0, 0));
        creature.Initiative = 4;

        Services(true, creature).Effects.Trigger(7, creature);

        // TURN_START fires Helpless, whose handler ends the creature's actions.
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
        creature.Character = creature.Character with { Combat = creature.Character.Combat with { SpellResistance = 100 } };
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
        creature.Character = creature.Character with { Combat = creature.Character.Combat with { SpellResistance = 100 } };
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
        creature.Character = creature.Character with { Combat = creature.Character.Combat with { SpellResistance = 100 } };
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
        creature.Character = creature.Character with { Identity = creature.Character.Identity with { TypeFlags = typeFlags } };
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
        RoundCreature? current = null;
        var loop = new StandInCombatServices([creature], null, null, c => current = c);

        loop.BeginTurn(creature);

        Assert.Same(creature, current);
    }
}
