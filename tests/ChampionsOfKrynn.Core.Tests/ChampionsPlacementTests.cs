using ModernGoldBox.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>CoK's combatants on the shared placement; the rules are tested in ModernGoldBox.Core.Tests.</summary>
public sealed class ChampionsPlacementTests
{
    private static readonly PlacementSettings Settings = new(GridDirection.South, 1);

    [Fact]
    public void CombatantsTakeTheirSquareAndFacing()
    {
        var player = Combatant(1, CombatSide.Player);
        var enemy = Combatant(2, CombatSide.Enemy);

        Assert.Empty(ChampionsPlacement.PlaceAll(new CombatArenaState(23), [player, enemy], Settings));

        Assert.Equal(new CombatPosition(27, 12), player.Position);
        Assert.Equal(GridDirection.SouthEast, player.Facing);
        Assert.Equal(new CombatPosition(32, 18), enemy.Position);
        Assert.Equal(GridDirection.NorthWest, enemy.Facing);
    }

    [Fact]
    public void ADemoStartsAtTheScriptsDistance()
    {
        // CS-4: CoK has no demo distance (combatst.pas:741-744).
        var enemy = Combatant(1, CombatSide.Enemy);
        ChampionsPlacement.PlaceAll(new CombatArenaState(23), [enemy], Settings with { DemoMode = true });
        Assert.Equal(new CombatPosition(32, 18), enemy.Position);
    }

    [Fact]
    public void APlacedRemovedCreatureIsPutOutOfPlay()
    {
        // combatst.pas:788-791.
        var removed = Combatant(1, CombatSide.Player);
        removed.Character.Status = CreatureStatus.Removed;

        Assert.Empty(ChampionsPlacement.PlaceAll(new CombatArenaState(23), [removed], Settings));

        Assert.False(removed.Character.InPlay);
        Assert.False(CombatCreatureGrid.OccupiesArena(removed));
    }

    [Fact]
    public void EveryoneWithoutASquareIsReportedInOrder()
    {
        var player = Combatant(1, CombatSide.Player);
        var enemy = Combatant(2, CombatSide.Enemy);
        Assert.Equal([player, enemy], ChampionsPlacement.PlaceAll(new CombatArenaState(25), [player, enemy], Settings));
    }

    private static CombatantState Combatant(int id, CombatSide side) => new(
        new Character(
            new CharacterIdentity(new(id), $"Combatant {id}", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new()),
        side,
        new(49, 24),
        side == CombatSide.Player);
}
