using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK) AimTargetMenu 1488-1493 (the ranged weapon FindDamagingRangedWeapon finds is passed to
// MakeAttack), AnimateMissile 1286-1352 and MakeAttack 914-918; magic.pas:1990-1991 (LightningPath shows a stretch, then strikes).
public sealed class ManualMissileTests
{
    private const byte Bow = 2;
    private const byte Arrows = 30;

    private static BaseItem Info(byte slot = 0, byte hands = 1, byte range = 0, byte flags = 0, byte rate = 0) =>
        new(slot, hands, 0, 0, 0, rate, 0, 0, 0, 1, 4, 0, range, 0xFF, flags, 0);

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Bow] = Info(hands: 2, range: 9, flags: 0x09, rate: 2);
        items[Arrows] = Info(slot: 8, hands: 0);
        return new BaseItemTable(items);
    }

    private static Item It(byte type, byte quantity = 0) =>
        new("Item", type, [0, 0, 0], 0, 0, true, 0, false, 0, quantity, 0, 0, 0, 0, null);

    private static RoundCreature Fighter(sbyte side, int x, params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Items = items;
            _w.Money = new Money(0, 0, 0);
            _w.Enabled = true;
            _w.Combat = character.Combat.With(_w => {
                _w.Side = side;
                _w.ClassMask = 0xFF;
                _w.BaseThac0 = 20;
                _w.BaseMovement = 12;
                _w.CurrentMovement = 6;
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
                _w.Current = [new AttackProfile(1, 1, 4, 0), new AttackProfile(0, 0, 0, 0)];
            });
        }))
        {
            X = x,
            Y = 5,
            IconSize = 1,
            AttacksLeft1 = 1,
            AttackForm = 1,
        };
    }

    private static FightAiServices Services(params RoundCreature[] creatures) =>
        new(creatures, new CombatState(new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray()), [], [], [], []),
            Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));

    [Fact]
    public void AnArcherShootingShowsAnArrowInFlightAndUsesItUp()
    {
        var archer = Fighter(0, 1, It(Bow), It(Arrows, quantity: 10));
        var target = Fighter(1, 8);
        var services = Services(archer, target);

        services.MakeManualAttack(archer, target);

        var flight = Assert.Single(services.Flights);
        // cbtacts.pas:1318-1322: an arrow flying east is the facing picture of animation slot 13 + (direction mod 4), one picture.
        Assert.Single(flight.Frames);
        Assert.InRange(flight.Frames[0].Cell, 13, 16);
        Assert.Equal(10, flight.Pace);
        // cbtacts.pas:926-957: the arrows used are taken off the quiver.
        Assert.True(archer.Character.Items.First(item => item.Type == Arrows).Quantity < 10);
    }

    // combatai.pas:398 and 468-474: the computer's shot passes the ranged weapon too (weaponItem is absolute weapon).
    [Fact]
    public void AComputerPlayedArcherShowsAnArrowInFlightAndUsesItUp()
    {
        var archer = Fighter(1, 1, It(Bow), It(Arrows, quantity: 10));
        var target = Fighter(0, 8);
        var services = Services(archer, target);

        services.MakeAttack(archer, target, true);

        Assert.Single(services.Flights);
        Assert.True(archer.Character.Items.First(item => item.Type == Arrows).Quantity < 10);
    }

    [Fact]
    public void AnUnarmedAttackerShowsNoMissile()
    {
        var fighter = Fighter(0, 1);
        var target = Fighter(1, 8);
        var services = Services(fighter, target);

        services.MakeManualAttack(fighter, target);

        Assert.Empty(services.Flights);
    }

    // magic.pas:1990-1991 (LightningPath) shows each stretch and then strikes the creature it reached.
    [Fact]
    public void WhatABoltDidToACreatureFollowsTheStretchThatReachedIt()
    {
        var caster1 = Fighter(0, 1);
        var victim = Fighter(1, 8);
        var services = Services(caster1, victim);
        var caster = services.Caster;
        List<string> shown = [];
        var (flights, cues) = (0, 0);
        services.Present = () =>
        {
            shown.Add(services.Flights.Count > flights ? "flight" : services.Cues.Cues[^1].Text);
            (flights, cues) = (services.Flights.Count, services.Cues.Cues.Count);
        };

        services.Cues.CreatureMessage(caster1, "before the bolt", false);
        caster.Flew!(MissileFlight.PlanStretch(1, 5, 4, 5)!);
        services.Cues.CreatureMessage(victim, "hit by the first stretch", false);
        caster.Flew!(MissileFlight.PlanStretch(4, 5, 8, 5)!);
        services.Cues.CreatureMessage(victim, "hit by the second stretch", false);

        Assert.Equal(["before the bolt", "flight", "hit by the first stretch", "flight", "hit by the second stretch"], shown);
    }

    // effhndlr.pas:1387-1402 with charhlp.pas:ScatterCombatIcon(1, 24, fireballSound): the small burst about the creature, no flight.
    [Fact]
    public void AnImmolatingCreatureShowsTheSmallBurstWithItsSoundAndBurnsItsNeighbor()
    {
        var burner = Fighter(1, 5);
        burner.Character.Effects = [new ModernGoldBox.Core.Characters.Effect(70, 0, 255, 0)];
        var neighbor = Fighter(0, 6);
        var before = neighbor.Character.HitPoints.Current;
        var services = Services(burner, neighbor);

        services.Effects.Trigger(15, burner);

        var flight = Assert.Single(services.Flights);
        Assert.Empty(flight.Positions);
        Assert.Equal(new ScatterBurst(24, 1, 5, 5, 11), flight.Burst);
        Assert.Equal(before - 1, neighbor.Character.HitPoints.Current);
        Assert.Contains(services.Cues.Cues, cue => cue.Text.Contains("from fire"));
        Assert.DoesNotContain(services.Cues.Cues, cue => cue.Text == "immolates");
    }
}
