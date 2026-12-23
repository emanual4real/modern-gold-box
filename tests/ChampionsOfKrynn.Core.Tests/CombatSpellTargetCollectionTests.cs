using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSpellTargetCollectionTests
{
    [Fact]
    public void CollectSpellTargetsReturnsSourceDistanceAndDirectionOrder()
    {
        // pathing.pas:SortTargets orders by doubled distance, then by the
        // source's non-transitive direction rule.
        var source = Combatant(1, new(10, 10));
        var farther = Combatant(2, new(14, 10), CombatSide.Enemy);
        var nearerEast = Combatant(3, new(12, 10), CombatSide.Enemy);
        var nearerSouth = Combatant(4, new(10, 12), CombatSide.Enemy);
        var session = new CombatSession(
            [source, farther, nearerEast, nearerSouth],
            new FixedRandom(1),
            arenaMap: new OpenArena());

        var targets = session.CollectSpellTargets(
            source.Position,
            1,
            6,
            GridDirection.Any);

        Assert.Equal(
            [source, nearerEast, nearerSouth, farther],
            targets.Select(entry => entry.Target));
    }

    [Fact]
    public void CollectSpellTargetsRejectsBlockedLineOfSight()
    {
        var source = Combatant(1, new(10, 10));
        var target = Combatant(2, new(13, 10), CombatSide.Enemy);
        var session = new CombatSession(
            [source, target],
            new FixedRandom(1),
            arenaMap: new OpenArena
            {
                BlockingCell = new(12, 10),
            });

        var targets = session.CollectSpellTargets(
            source.Position,
            1,
            6,
            GridDirection.Any);

        Assert.DoesNotContain(target, targets.Select(entry => entry.Target));
    }

    [Fact]
    public void AimTargetsListEveryoneInSightNearestFirstWithTheAimer()
    {
        // cbtacts.pas:1752-1765 BuildAimTargets: BuildTargetList at radius
        // 127 in any direction, sorted (pathing.pas SortTargets), kept by
        // CanTarget, which allows the aimer itself (lines 661-664). Reach
        // is left to the Aim menu, so a distant enemy and an ally stay.
        var aimer = Combatant(1, new(10, 10));
        var ally = Combatant(2, new(10, 12));
        var far = Combatant(3, new(30, 10), CombatSide.Enemy);
        var adjacent = Combatant(4, new(11, 10), CombatSide.Enemy);
        var hidden = Combatant(5, new(13, 11), CombatSide.Enemy);
        var session = new CombatSession(
            [aimer, ally, far, adjacent, hidden],
            new FixedRandom(1),
            arenaMap: new OpenArena
            {
                BlockingCell = new(12, 11),
            });

        Assert.Equal(
            [aimer, adjacent, ally, far],
            session.GetAimTargets(aimer.Character.Identity.Id));
    }

    private static CombatantState Combatant(
        int id,
        CombatPosition position,
        CombatSide side = CombatSide.Player) =>
        new(
            new Character(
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
                Appearance = new() { IconDimensions = 1 },
            },
            side,
            position,
            isPartyMember: side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public CombatPosition? BlockingCell { get; init; }

        public int? GetMovementCost(CombatPosition position) =>
            1;

        public int GetBlockingLevel(CombatPosition position) =>
            position == BlockingCell ? 10 : 0;

        public int GetClearance(CombatPosition position) =>
            1;

        public bool IsStinkingCloud(CombatPosition position) =>
            false;
    }
}
