using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Tests;

// OVL13.PAS:674-785, with the table of POOLVARS.PAS:910-918.
public sealed class PoolTurnUndeadTests
{
    private sealed class Rolls(params int[] rolls) : IRandom
    {
        private int next;

        public int Next(int minimumInclusive, int maximumInclusive) => rolls[next++];
    }

    private static CombatCreature Undead(sbyte rank) =>
        new(new PoolCharacter { Name = rank.ToString(), UndeadRank = rank });

    private static (List<int> Turned, List<int> Destroyed, bool Any) Turn(
        int level, IReadOnlyList<CombatCreature> enemies, int count, int roll)
    {
        List<int> turned = [], destroyed = [];
        int Index(CombatCreature creature) => enemies.ToList().IndexOf(creature);
        var any = PoolTurnUndead.Resolve(
            level, () => enemies, new Rolls(count, roll), target => turned.Add(Index(target)),
            target =>
            {
                destroyed.Add(Index(target));
                target.Character.Status = ModernGoldBox.Core.Characters.CreatureStatus.Gone;
            });
        return (turned, destroyed, any);
    }

    [Fact]
    public void TheLowestRankGoesFirstAndAFailureEndsTheTurn()
    {
        // A level 1 cleric needs 10 against rank 1, 13 against rank 2 and 16 against rank 3.
        var (turned, destroyed, any) = Turn(1, [Undead(3), Undead(2), Undead(1), Undead(0)], 12, 13);

        Assert.Equal([2, 1], turned);
        Assert.Empty(destroyed);
        Assert.True(any);
    }

    [Fact]
    public void ReachIsGivenBackForTheDestroyedUpToSix()
    {
        // A level 9 cleric's entry against rank 1 is -1: destroyed. A reach of 1 goes on while six last.
        var enemies = Enumerable.Range(0, 8).Select(_ => Undead(1)).ToList();

        var (_, destroyed, _) = Turn(9, enemies, 1, 1);

        Assert.Equal(6, destroyed.Count);
    }

    [Fact]
    public void NothingHappensWhenTheRollIsLow()
    {
        var (turned, destroyed, any) = Turn(1, [Undead(1)], 5, 9);

        Assert.False(any);
        Assert.Empty(turned);
        Assert.Empty(destroyed);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 8)]
    [InlineData(13, 9)]
    [InlineData(14, 10)]
    public void TheClericLevelPicksTheColumn(int level, int column) => Assert.Equal(column, PoolTurnUndead.Column(level));
}
