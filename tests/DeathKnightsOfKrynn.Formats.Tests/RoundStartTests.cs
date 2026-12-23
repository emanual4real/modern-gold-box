using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK) lines 269-300 and 603-609 and charhlp.pas lines 852-866.
public sealed class RoundStartTests
{
    [Theory]
    [InlineData(0, -4)]
    [InlineData(2, -4)]
    [InlineData(3, -3)]
    [InlineData(5, -1)]
    [InlineData(6, 0)]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(18, 3)]
    [InlineData(19, 3)]
    [InlineData(20, 3)]
    [InlineData(21, 4)]
    [InlineData(23, 4)]
    [InlineData(24, 5)]
    [InlineData(25, 5)]
    [InlineData(26, 0)]
    public void DexterityAdjustsInitiative(int dexterity, int expected)
    {
        Assert.Equal(expected, RoundStart.DexMissileAdjust((byte)dexterity));
    }

    // Lines 603-609: an odd round adds one before halving.
    [Theory]
    [InlineData(3, 0, 1)]
    [InlineData(3, 1, 2)]
    [InlineData(2, 1, 1)]
    [InlineData(255, 1, 0)] // the byte wraps to 0, as Inc does on a Byte
    public void AnOddRoundRoundsHalfAnAttackUp(int rate, int round, int expected)
    {
        Assert.Equal(expected, RoundStart.AttacksFromRate((byte)rate, round));
    }

    private sealed class Services(bool cloud = false) : IRoundStartServices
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
        RoundStart.BeginRound(creature, surprise, round, new DiceRoller(new CombatRollsTests.Scripted([roll])), new Services(cloud));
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

    [Theory]
    [InlineData(3, 6, 3)]    // dexterity 3: -3; roll 6 gives 3
    [InlineData(3, 3, 1)]    // 3 - 3 = 0 is below 1, which becomes 1
    [InlineData(18, 6, 9)]   // dexterity 18: +3
    public void InitiativeIsADieRollPlusDexterityNotBelowOne(int dexterity, int roll, int expected)
    {
        Assert.Equal(expected, Begin(Creature((byte)dexterity), roll).Initiative);
    }

    // Lines 288-290: a surprised side loses 6; a negative result becomes 0.
    [Theory]
    [InlineData(0, 1, 6, 0)]    // party creature, surprise bit 0 set: 6 - 6 = 0
    [InlineData(0, 1, 3, 0)]    // 3 - 6 < 0 becomes 0
    [InlineData(1, 1, 3, 3)]    // monsters, only bit 0 set: not surprised
    [InlineData(1, 2, 6, 0)]    // monsters, bit 1 set
    public void ASurprisedSideLosesSix(int side, int mask, int roll, int expected)
    {
        Assert.Equal(expected, Begin(Creature(10, (sbyte)side), roll, (byte)mask).Initiative);
    }

    [Fact]
    public void ACreatureNotEnabledHasNoInitiative()
    {
        Assert.Equal(0, Begin(Creature(10, enabled: false), roll: 6).Initiative);
    }
}
