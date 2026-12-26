using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// cbtacts.pas BeginRound: CoK 206-240, DKK 269-300. DexMissileAdjust: charhlp.pas CoK 811-827, DKK 852-866.
public sealed class CombatRoundStartTests
{
    private sealed class TestCharacter : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Test";
        public bool InPlay { get; init; } = true;
        public int CurrentHitPoints => 10;
        public int MaximumHitPoints => 10;
        public byte Dexterity { get; init; } = 10;
        public byte SecondaryAttackRate { get; init; } = 3;
        public byte AttackLevel => 5;

        public byte IconDimensions => 1;
    }

    private sealed class FixedRoll(int roll) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Assert.Equal((1, 6), (minimumInclusive, maximumInclusive));
            return roll;
        }
    }

    private sealed class Services(bool cloud = false) : IRoundStartServices<CombatCreature>
    {
        public bool InStinkingCloud(CombatCreature creature) => cloud;

        public void RecalcAttacksLeft(CombatCreature creature)
        {
            Assert.False(creature.Attacked); // cleared before the recount, or the old count would limit the new one
            creature.AttacksLeft1 = 7;
        }

        public byte AdjustMoveAttackRate(CombatCreature creature, byte rate) => (byte)(rate * 2);

        public byte RecalcMovement(CombatCreature creature) => 24;
    }

    private static CombatCreature Begin(
        CombatCreature creature, int roll = 4, byte surprise = 0, int round = 0, bool cloud = false)
    {
        CombatRoundStart.BeginRound(creature, surprise, round, new DiceRoller(new FixedRoll(roll)), new Services(cloud));
        return creature;
    }

    [Fact]
    public void ItResetsTheRoundStateAndAsksTheGame()
    {
        var creature = new CombatCreature(new TestCharacter()) { SpellCast = 9, Attacked = true };

        Begin(creature, roll: 4, round: 1);

        Assert.Equal(0, creature.SpellCast);
        Assert.True(creature.CanCast);
        Assert.True(creature.CanUseItem);
        Assert.False(creature.Attacked);
        Assert.Equal(2, creature.AttackForm);
        Assert.Equal(7, creature.AttacksLeft1);
        Assert.Equal(3, creature.AttacksLeft2); // rate 3 doubled by the effects, then (6 + 1) div 2
        Assert.Equal(5, creature.SweepTargets);
        Assert.Equal(24, creature.Movement);
        Assert.Equal(4, creature.Initiative);
    }

    // The source clears these at the creature's own turn (combat.pas: CoK 197-199, DKK 244-246), and the target not at all.
    [Fact]
    public void GuardTargetAndFlankingCountsLastIntoTheRound()
    {
        var target = new CombatCreature(new TestCharacter());
        var creature = new CombatCreature(new TestCharacter())
        {
            Guarding = true,
            Target = target,
            AttacksTaken = 2,
            AttackAngles = 3,
        };

        Begin(creature);

        Assert.True(creature.Guarding);
        Assert.Same(target, creature.Target);
        Assert.Equal(2, creature.AttacksTaken);
        Assert.Equal(3, creature.AttackAngles);
    }

    [Fact]
    public void AStinkingCloudStopsCasting() =>
        Assert.False(Begin(new(new TestCharacter()), cloud: true).CanCast);

    [Fact]
    public void ACreatureOutOfPlayHasNoInitiative() =>
        Assert.Equal(0, Begin(new(new TestCharacter { InPlay = false }), roll: 6).Initiative);

    [Theory]
    [InlineData(3, 6, 3)]
    [InlineData(3, 3, 1)] // 3 - 3 is below 1, which becomes 1
    [InlineData(18, 6, 9)]
    public void InitiativeIsADieRollPlusDexterityAndAtLeastOne(int dexterity, int roll, int expected) =>
        Assert.Equal(expected, CombatRoundStart.Initiative(roll, (byte)dexterity, CombatSide.Player, 0));

    // "(side + 1) and mask": bit 0 is the party's side, bit 1 the monsters'.
    [Theory]
    [InlineData(CombatSide.Player, 1, 6, 0)]
    [InlineData(CombatSide.Player, 1, 3, 0)] // 3 - 6 is below 0, which becomes 0
    [InlineData(CombatSide.Player, 2, 3, 3)]
    [InlineData(CombatSide.Enemy, 1, 3, 3)]
    [InlineData(CombatSide.Enemy, 2, 6, 0)]
    public void ASurprisedSideLosesSix(CombatSide side, int mask, int roll, int expected) =>
        Assert.Equal(expected, CombatRoundStart.Initiative(roll, 10, side, (byte)mask));

    [Theory]
    [InlineData(0, -4)]
    [InlineData(2, -4)]
    [InlineData(3, -3)]
    [InlineData(5, -1)]
    [InlineData(6, 0)]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(18, 3)]
    [InlineData(20, 3)]
    [InlineData(21, 4)]
    [InlineData(23, 4)]
    [InlineData(24, 5)]
    [InlineData(25, 5)]
    [InlineData(26, 0)]
    public void DexterityAdjustsInitiativeAndMissiles(int dexterity, int expected) =>
        Assert.Equal(expected, DexterityRules.MissileAdjustment((byte)dexterity));
}
