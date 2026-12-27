using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class CombatCreatureTests
{
    private sealed class TestCharacter : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name { get; init; } = "Test";
        public bool InPlay { get; set; } = true;
        public int CurrentHitPoints { get; set; } = 10;
        public int MaximumHitPoints { get; set; } = 10;
        public byte Dexterity { get; set; } = 10;
        public byte SecondaryAttackRate { get; set; }
        public byte AttackLevel { get; set; } = 1;

        public byte IconDimensions => 1;
    }

    [Fact]
    public void SidesFollowThePascalNumbering()
    {
        // c_side.pas, both Krynn games: PLAYER = 0, ENEMY = 1.
        Assert.Equal(0, (byte)CombatSide.Player);
        Assert.Equal(1, (byte)CombatSide.Enemy);
    }

    [Fact]
    public void ASideIsStoredOnTheCreatureUnlessAGameOverridesIt()
    {
        var creature = new CombatCreature(new TestCharacter());

        Assert.Equal(CombatSide.Player, creature.Side);
        creature.Side = CombatSide.Enemy;
        Assert.Equal(CombatSide.Enemy, creature.Side);
    }

    [Fact]
    public void ANewCombatantHoldsNoRoundState()
    {
        var combatant = new CombatCreature(new TestCharacter());

        Assert.Equal("Test", combatant.Character.Name);
        Assert.Equal(0, combatant.SpellCast);
        Assert.False(combatant.Guarding);
        Assert.False(combatant.Fleeing);
        Assert.False(combatant.Panicked);
        Assert.Null(combatant.Target);
        Assert.False(combatant.IsPlaced);
    }

    [Fact]
    public void ACombatantIsPlacedOnceItsIconHasASize()
    {
        var combatant = new CombatCreature(new TestCharacter()) { X = 3, Y = 4, IconSize = 1, Facing = GridDirection.East };

        Assert.True(combatant.IsPlaced);
        Assert.Equal(GridDirection.East, combatant.Facing);
        combatant.IconSize = 0;
        Assert.False(combatant.IsPlaced);
    }

    [Fact]
    public void ATargetIsAnotherCombatant()
    {
        var attacker = new CombatCreature(new TestCharacter { Name = "A" }) { Side = CombatSide.Player };
        var defender = new CombatCreature(new TestCharacter { Name = "B" }) { Side = CombatSide.Enemy };

        attacker.Target = defender;

        Assert.Same(defender, attacker.Target);
        Assert.NotEqual(attacker.Side, attacker.Target.Side);
    }

    [Fact]
    public void TheCharacterCanBeReplacedWithoutLosingRoundState()
    {
        var combatant = new CombatCreature(new TestCharacter()) { Initiative = -3, AttacksLeft1 = 2 };

        combatant.Character = new TestCharacter { Name = "Changed" };

        Assert.Equal("Changed", combatant.Character.Name);
        Assert.Equal(-3, combatant.Initiative);
        Assert.Equal(2, combatant.AttacksLeft1);
    }
}
