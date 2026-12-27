using Krynn.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using Xunit;

namespace Krynn.Core.Tests;

// DKK cbtacts.pas:681-770 and gdconsts.pas:240; the user chose it for both games (CB-2 to CB-4, 2026-12-24).
public sealed class TurnUndeadRulesTests
{
    private sealed class Who(int cleric = 0, int paladin = 0) : ICasterLevelSubject
    {
        public int ClassLevel(int classId) => classId switch { 0 => cleric, 3 => paladin, _ => 0 };

        public byte RobeOrder => 0;
    }

    private sealed class Body : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Undead";
        public bool InPlay => true;
        public int CurrentHitPoints => 1;
        public int MaximumHitPoints => 1;
        public byte Dexterity => 10;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 1;

        public byte IconDimensions => 1;
    }

    private sealed class Host(params int[] levels) : ITurnUndeadHost<CombatCreature>
    {
        private readonly List<(CombatCreature Creature, int Level)> undead =
            [.. levels.Select(level => (new CombatCreature(new Body()), level))];

        public List<int> Turned { get; } = [];

        public List<int> Destroyed { get; } = [];

        public IReadOnlyList<CombatCreature> EnemiesInSight() => [.. undead.Select(entry => entry.Creature)];

        public int UndeadLevel(CombatCreature creature) => undead.Single(entry => entry.Creature == creature).Level;

        public void Turn(CombatCreature target) => Take(target, Turned);

        public void Destroy(CombatCreature target) => Take(target, Destroyed);

        private void Take(CombatCreature target, List<int> list)
        {
            list.Add(UndeadLevel(target));
            undead.RemoveAll(entry => entry.Creature == target);
        }
    }

    private sealed class Scripted(params int[] rolls) : IRandom
    {
        private int next;

        public List<int> Sides { get; } = [];

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Sides.Add(maximumInclusive);
            return rolls[next++];
        }
    }

    [Theory]
    [InlineData(5, 0, 0, 0, 5)]
    [InlineData(0, 5, 0, 0, 3)]  // a paladin counts 2 levels less
    [InlineData(4, 5, 0, 0, 4)]
    [InlineData(6, 0, 2, 0, 8)]  // Majere adds 2
    [InlineData(9, 0, 0, 0, 9)]
    [InlineData(13, 0, 0, 0, 9)]
    [InlineData(14, 0, 0, 0, 10)]
    [InlineData(12, 0, 2, 0, 10)]
    [InlineData(5, 0, 0, 3, 2)]
    [InlineData(2, 0, 0, 3, 0)]
    public void TheColumnFollowsLevelDeityAndZone(int cleric, int paladin, int deity, int offset, int expected) =>
        Assert.Equal(expected, TurnUndeadRules.Column(new Who(cleric, paladin), (sbyte)deity, offset));

    [Theory]
    [InlineData(0, 2, false)]
    [InlineData(0, 3, true)]
    [InlineData(1, 0, true)]
    [InlineData(0, 0, false)]
    public void ClericsAndPaladinsAboveLevelTwoTurn(int cleric, int paladin, bool expected) =>
        Assert.Equal(expected, TurnUndeadRules.CanTurn(new Who(cleric, paladin)));

    [Fact]
    public void TurningAffectsOneD12()
    {
        var host = new Host(1, 1, 1);
        var random = new Scripted(10, 2);

        var (roll, any) = TurnUndeadRules.Resolve(4, TurnUndeadTable.Default, new DiceRoller(random), host);

        Assert.Equal((10, true), (roll, any));
        Assert.Equal([1, 1], host.Turned);
        Assert.Equal([20, 12], random.Sides);
    }

    [Fact]
    public void DestroyingAffectsOneD6PlusSix()
    {
        var host = new Host([.. Enumerable.Repeat(1, 10)]);
        var random = new Scripted(10, 1);

        TurnUndeadRules.Resolve(8, TurnUndeadTable.Default, new DiceRoller(random), host);

        Assert.Equal(7, host.Destroyed.Count);
        Assert.Equal([20, 6], random.Sides);
    }

    // Column 9: level 7 needs 1 (turned, so 1d12 = 2), level 1 needs -1: destroying goes on until six were affected in all.
    [Fact]
    public void DestroyingGoesOnToSixAffected()
    {
        var host = new Host([7, .. Enumerable.Repeat(1, 10)]);

        TurnUndeadRules.Resolve(9, TurnUndeadTable.Default, new DiceRoller(new Scripted(10, 2)), host);

        Assert.Equal([7], host.Turned);
        Assert.Equal(5, host.Destroyed.Count);
    }

    [Fact]
    public void AFailedLevelTriesTheNextLower()
    {
        // Column 3: level 9 needs 99, level 1 needs 4.
        var host = new Host(9, 1);

        TurnUndeadRules.Resolve(3, TurnUndeadTable.Default, new DiceRoller(new Scripted(4, 12)), host);

        Assert.Equal([1], host.Turned);
    }

    [Fact]
    public void NoUndeadRollsOnlyTheD20()
    {
        var random = new Scripted(20);

        Assert.False(TurnUndeadRules.Resolve(5, TurnUndeadTable.Default, new DiceRoller(random), new Host(0)).Any);
        Assert.Equal([20], random.Sides);
    }

    [Fact]
    public void AnImmuneLevelIsNeverTurned()
    {
        Assert.Equal(10, TurnUndeadTable.Default[12, 10]);
        Assert.Equal(99, TurnUndeadTable.Default.WithImmuneLevel(12)[12, 10]);
        Assert.Equal(16, TurnUndeadTable.Default.WithImmuneLevel(12)[11, 8]);
    }
}
