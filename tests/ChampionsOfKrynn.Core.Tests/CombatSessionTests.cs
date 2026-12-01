using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSessionTests
{
    [Fact]
    public void BeginsRoundInDescendingInitiativeOrder()
    {
        var random = new SequenceRandom(5, 2);
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, second], random);
        session.Start();

        session.BeginRound();

        Assert.Same(first, session.Order[0]);
        Assert.Same(second, session.Order[1]);
        Assert.Equal(1, session.Round);
    }

    [Fact]
    public void ResolvesInitiativeTiesThroughInjectedRandomness()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, second], new SequenceRandom(4, 4, 1));
        session.Start();

        session.BeginRound();

        Assert.Same(second, session.Order[0]);
    }

    [Fact]
    public void SurpriseCanRemovePlayerInitiative()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession([player, enemy], new FixedRandom(2));
        session.Start();

        session.BeginRound(surpriseMask: 1);

        Assert.Equal(0, player.Initiative);
        Assert.Equal(2, enemy.Initiative);
    }

    [Fact]
    public void OutOfPlayCombatantReceivesNoInitiative()
    {
        var combatant = CreateCombatant(1, new(1, 1));
        combatant.Character.InPlay = false;
        var session = new CombatSession([combatant], new FixedRandom(6));
        session.Start();

        session.BeginRound();

        Assert.Equal(0, combatant.Initiative);
    }

    [Fact]
    public void RejectsDuplicateCombatantCells()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(1, 1));

        Assert.Throws<ArgumentException>(
            () => new CombatSession([first, second], new FixedRandom(1)));
    }

    [Fact]
    public void PositionEnforcesArenaBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(50, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatPosition(0, 25));
    }

    [Fact]
    public void TargetEligibilityRequiresAnInPlayOpposingCombatant()
    {
        var player = CreateCombatant(1, new(1, 1));
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession([player, enemy], new FixedRandom(1));

        Assert.True(session.CanTarget(player.Character.Identity.Id, enemy.Character.Identity.Id));
        Assert.False(session.CanTarget(player.Character.Identity.Id, player.Character.Identity.Id));
        enemy.Character.InPlay = false;
        Assert.False(session.CanTarget(
            player.Character.Identity.Id,
            enemy.Character.Identity.Id));
    }

    [Fact]
    public void SetsTargetOnlyWhenEligible()
    {
        var player = CreateCombatant(1, new(1, 1));
        var ally = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([player, ally], new FixedRandom(1));

        Assert.False(session.SetTarget(
            player.Character.Identity.Id,
            ally.Character.Identity.Id));
        Assert.Null(player.Target);
        Assert.True(session.SetTarget(
            player.Character.Identity.Id,
            ally.Character.Identity.Id,
            allowSameSide: true));
        Assert.Equal(ally.Character.Identity.Id, player.Target);
    }

    [Fact]
    public void MovesOnlyToUnoccupiedCells()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        var session = new CombatSession([first, second], new FixedRandom(1));

        Assert.False(session.TryMove(first.Character.Identity.Id, new(2, 1)));
        Assert.True(session.TryMove(first.Character.Identity.Id, new(1, 2)));
        Assert.Equal(new CombatPosition(1, 2), first.Position);
    }

    [Fact]
    public void MovementConsumesArenaTerrainCost()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(3, 1));
        var session = new CombatSession(
            [first, second],
            new FixedRandom(1),
            arenaMap: new FixedArenaMap(new CombatPosition(1, 2), 3));
        first.Movement = 3;

        Assert.True(session.TryMove(first.Character.Identity.Id, new(1, 2)));
        Assert.Equal(0, first.Movement);
        Assert.True(session.TryMove(first.Character.Identity.Id, new(2, 2)));
        Assert.Equal(0, first.Movement);
    }

    [Fact]
    public void ReachableCellsRespectMovementAndOccupancy()
    {
        var first = CreateCombatant(1, new(1, 1));
        var second = CreateCombatant(2, new(2, 1));
        first.Movement = 2;
        var session = new CombatSession([first, second], new FixedRandom(1));

        var reachable = session.ReachableCells(
            first.Character.Identity.Id,
            position => 1);

        Assert.Contains(new CombatPosition(1, 0), reachable);
        Assert.DoesNotContain(second.Position, reachable);
        Assert.DoesNotContain(new CombatPosition(1, 3), reachable);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side = CombatSide.Player)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new() { MovementBase = 12 },
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                return minimumInclusive;
            }

            return Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
        }
    }

    private sealed class FixedArenaMap(CombatPosition costly, int cost) : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) =>
            position == costly ? cost : 1;
    }
}
