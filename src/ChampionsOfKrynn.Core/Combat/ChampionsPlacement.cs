using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// Puts CoK's combatants on the arena through the shared <see cref="CombatPlacement"/> (combatst.pas:721-813
/// PlaceAllCreatures). The old <see cref="CombatSession"/> lays the bodies of fallen members itself
/// (<see cref="CombatSession.RecordStartingBodies"/>).
/// </summary>
public static class ChampionsPlacement
{
    /// <summary>Sets each combatant's position and facing.</summary>
    /// <returns>The combatants that found no square, in order.</returns>
    /// <param name="bodies">Given the fallen members' bodies, for the caller to lay on the arena (combatst.pas:776-787).</param>
    public static IReadOnlyList<CombatantState> PlaceAll(
        CombatArenaState arena,
        IReadOnlyList<CombatantState> combatants,
        PlacementSettings settings,
        List<PlacedBody>? bodies = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        var result = CombatPlacement.PlaceAll(
            arena,
            [.. combatants.Select((combatant, index) => new PlacementCreature(
                combatant.Side,
                combatant.IsInPlay,
                // PORT DEFECT: an icon size of 0 covers no cell in the source (combatst.pas:772); CoK's port gives it one
                // cell everywhere (CombatCreatureGrid.GetIconSize).
                CombatCreatureGrid.GetIconSize(combatant),
                combatant.IsPartyMember,
                index,
                LosesIcon: combatant.Character.Status == CreatureStatus.Removed))],
            settings);

        bodies?.AddRange(result.Bodies);
        var unplaced = result.Removed.Select(creature => creature.Index).ToHashSet();
        foreach (var placed in result.Creatures)
        {
            var combatant = combatants[placed.Creature.Index];
            combatant.Facing = placed.Facing;
            if (!placed.Placed)
            {
                unplaced.Add(placed.Creature.Index);
                continue;
            }
            combatant.MoveTo(new(placed.X, placed.Y));
            combatant.IconSize = placed.IconSize;
            // combatst.pas:788-791: a placed Removed creature is put out of play.
            if (placed.Creature.LosesIcon)
            {
                combatant.Character.InPlay = false;
            }
        }
        return [.. combatants.Where((_, index) => unplaced.Contains(index))];
    }
}
