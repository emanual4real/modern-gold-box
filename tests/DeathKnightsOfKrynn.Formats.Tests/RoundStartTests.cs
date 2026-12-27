using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// DKK's creature on the shared round start (cbtacts.pas, DKK, 269-300); the rule itself is tested in CombatRoundStartTests.
public sealed class RoundStartTests
{
    private sealed class Services(bool cloud = false) : IRoundStartServices<RoundCreature>
    {
        public bool InStinkingCloud(RoundCreature creature) => cloud;

        public void RecalcAttacksLeft(RoundCreature creature) => creature.AttacksLeft1 = 7;

        public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => rate;

        public byte RecalcMovement(RoundCreature creature) => 24;
    }

    private static RoundCreature Creature(byte dexterity, sbyte side = 0, bool enabled = true, byte rate2 = 4)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[(int)AbilityIndex.Dexterity] = new(dexterity, dexterity);
        return new(character.With(_w => {
            _w.Enabled = enabled;
            _w.Abilities = abilities;
            _w.Combat = character.Combat.With(_w => { _w.Side = side; _w.SecondaryAttackRate = rate2; });
         }));
    }

    private static RoundCreature Begin(RoundCreature creature, int roll, byte surprise = 0, int round = 0, bool cloud = false)
    {
        CombatRoundStart.BeginRound(creature, surprise, round, new DiceRoller(new CombatRollsTests.Scripted([roll])), new Services(cloud));
        return creature;
    }

    // DECIDED (user, 2026-12-23, Fix; CH-D2, copying CoK cbtacts.pas:227 and charhlp.pas:750-765): the sweep budget is the attack level each turn.
    [Fact]
    public void TheRoundStartSetsTheSweepBudgetToTheAttackLevel()
    {
        var fighter = Creature(10);
        var levels = new sbyte[8];
        levels[2] = 6;
        levels[4] = 3;
        fighter.Character = fighter.Character.With(_w => { _w.Progression = fighter.Character.Progression.With(_w => { _w.ClassLevels = levels; }); });
        Assert.Equal(6, Begin(fighter, roll: 4).SweepTargets);
        var paladin = Creature(10);
        paladin.Character = paladin.Character.With(_w => { _w.Progression = paladin.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 7, 0, 0, 0, 0]; }); });
        Assert.Equal(7, Begin(paladin, roll: 4).SweepTargets); // a Paladin sweeps too (user, 2026-12-23)
        var mage = Creature(10);
        mage.Character = mage.Character.With(_w => { _w.Progression = mage.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 4, 0, 0]; }); });
        Assert.Equal(1, Begin(mage, roll: 4).SweepTargets); // a character without a fighting class gets 1
    }

    [Fact]
    public void TheRoundStartResetsTheCreatureAndAsksTheServices()
    {
        var creature = Creature(10);
        creature.SpellCast = 9;
        creature.Attacked = true;
        Begin(creature, roll: 4, round: 1);

        Assert.Equal(0, creature.SpellCast);
        Assert.True(creature.CanCast);
        Assert.True(creature.CanUseItem);
        Assert.False(creature.Attacked);
        Assert.Equal(2, creature.AttackForm);
        Assert.Equal(7, creature.AttacksLeft1);
        Assert.Equal(2, creature.AttacksLeft2); // rate 4, odd round: (4 + 1) div 2
        Assert.Equal(24, creature.Movement);
        Assert.Equal(4, creature.Initiative);
    }

    [Fact]
    public void AStinkingCloudStopsCasting()
    {
        Assert.False(Begin(Creature(10), roll: 3, cloud: true).CanCast);
    }
}
