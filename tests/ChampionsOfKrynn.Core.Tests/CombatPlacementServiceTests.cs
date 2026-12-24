using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatPlacementServiceTests
{
    [Fact]
    public void QuadFullyOffMatchesSourceBothAxisRule()
    {
        // combatst.pas:549-555 requires both grid axes to be outside.
        Assert.False(CombatPlacementService.QuadFullyOff(-1, 3));
        Assert.False(CombatPlacementService.QuadFullyOff(4, 6));
        Assert.True(CombatPlacementService.QuadFullyOff(-1, 6));
        Assert.True(CombatPlacementService.QuadFullyOff(11, -1));
    }

    [Fact]
    public void PlacesPlayerAndEnemyAtSourceQuadrantStarts()
    {
        // combatst.pas:598-719 starts ring zero in ringQuadrantTable and
        // maps each quadrant start through the 11x6 skewed team grids.
        var player = Combatant(1, CombatSide.Player);
        var enemy = Combatant(2, CombatSide.Enemy);
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        var unplaced = service.PlaceAll(
            [player, enemy],
            GridDirection.South,
            monsterDistance: 1);

        Assert.Empty(unplaced);
        Assert.Equal(new CombatPosition(27, 12), player.Position);
        Assert.Equal(new CombatPosition(32, 18), enemy.Position);
        Assert.Equal(GridDirection.SouthEast, player.Facing);
        Assert.Equal(GridDirection.NorthWest, enemy.Facing);
    }

    [Fact]
    public void PlacementReservesEveryOccupiedIconCell()
    {
        var first = Combatant(1, CombatSide.Player, iconSize: 4);
        var second = Combatant(2, CombatSide.Player);
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        var unplaced = service.PlaceAll(
            [first, second],
            GridDirection.South,
            monsterDistance: 1);

        Assert.Empty(unplaced);
        Assert.NotEqual(first.Position, second.Position);
        var firstTiles = GridIconFootprint.GetTiles(
            new(first.Position.X, first.Position.Y),
            4);
        Assert.DoesNotContain(
            firstTiles,
            tile =>
                tile.X == second.Position.X &&
                tile.Y == second.Position.Y);
    }

    [Fact]
    public void ZeroIconDimensionUsesOneCell()
    {
        var player = Combatant(
            1,
            CombatSide.Player,
            iconSize: 0);
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        var unplaced = service.PlaceAll(
            [player],
            GridDirection.South,
            monsterDistance: 0);

        Assert.Empty(unplaced);
        Assert.NotEqual(
            new CombatPosition(49, 24),
            player.Position);
    }

    [Fact]
    public void ImpassableArenaReportsEveryUnplacedCombatant()
    {
        var player = Combatant(1, CombatSide.Player);
        var enemy = Combatant(2, CombatSide.Enemy);
        var service = new CombatPlacementService(
            new CombatArenaState(25));

        var unplaced = service.PlaceAll(
            [player, enemy],
            GridDirection.South,
            monsterDistance: 1);

        Assert.Equal([player, enemy], unplaced);
    }

    [Fact]
    public void PlacementRejectsNonMapFacingValues()
    {
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.PlaceAll(
                [Combatant(1, CombatSide.Player)],
                GridDirection.Any,
                0));
    }

    [Fact]
    public void PlacementInitializesSourceNonPartyMorale()
    {
        var ally = Combatant(
            1,
            CombatSide.Player);
        ally = new CombatantState(
            ally.Character,
            CombatSide.Player,
            ally.Position,
            isPartyMember: false);
        ally.Character.Identity.SetNpc(0);
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        service.PlaceAll(
            [ally],
            GridDirection.South,
            monsterDistance: 1,
            nonPartyMorale: 25);

        Assert.Equal(0x99, ally.Character.Identity.Npc);
    }

    [Fact]
    public void PlacedRemovedCreatureIsPutOutOfPlay()
    {
        // combatst.pas:787-791: a placed Removed creature gets inPlay 0
        // and icon size 0, so it stays off the creature grid.
        var removed = Combatant(1, CombatSide.Player);
        removed.Character.Status = CreatureStatus.Removed;
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        var unplaced = service.PlaceAll(
            [removed],
            GridDirection.South,
            monsterDistance: 1);

        Assert.Empty(unplaced);
        Assert.False(removed.Character.InPlay);
        Assert.False(CombatCreatureGrid.OccupiesArena(removed));
    }

    [Fact]
    public void OutOfPlayCreaturesDoNotSizeTheFormation()
    {
        // charhlp.pas:CountTeams, lines 1362-1374, gives two in-play members
        // one row, so the third creature starts a new leg (combatst.pas:
        // 661-686) rather than finishing the first.
        var party = Enumerable.Range(1, 5)
            .Select(id => Combatant(id, CombatSide.Player))
            .ToArray();
        foreach (var downed in party.Skip(2))
        {
            downed.Character.InPlay = false;
        }
        var service = new CombatPlacementService(
            new CombatArenaState(23));

        var unplaced = service.PlaceAll(
            party,
            GridDirection.South,
            monsterDistance: 1);

        Assert.Empty(unplaced);
        Assert.Equal(new CombatPosition(26, 11), party[1].Position);
        Assert.Equal(new CombatPosition(25, 11), party[2].Position);
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        byte iconSize = 1)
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
            Appearance = new()
            {
                IconDimensions = iconSize,
            },
        };
        return new(
            character,
            side,
            new(49, 24),
            side == CombatSide.Player);
    }
}
