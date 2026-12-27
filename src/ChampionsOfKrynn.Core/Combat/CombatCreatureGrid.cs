using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// cbtmap.pas:230-247 BuildArenaArrays: the 50x25 creature grid, holding
/// for each arena cell the creature whose icon footprint covers it, and
/// cbtmap.pas:249-258 GetArenaContents, which reads it.
/// </summary>
/// <remarks>
/// The source fills the grid from each combat slot with a nonzero
/// <c>arenaLoc.size</c>, in slot order, so a later slot overwrites an
/// earlier one on a shared cell. The size is zeroed when a creature goes
/// down (cbtmap.pas:566 CreatureDowned), is put out of play
/// (fxengine.pas:672 PutOutOfPlayWithStatus) or is placed out of play or
/// Removed (combatst.pas:776, 790), and set again when it revives
/// (cbtmap.pas:589 IsValidCreatureLoc). The port derives that membership
/// from the creature's state instead of a separate size byte: a creature
/// is on the grid while it is in play, or while it is Exploded and waiting
/// for ProcessExplodingCreatures (cbtacts.pas:358-359 and
/// fxengine.pas:1133-1135 skip CreatureDowned until then). Combatant list
/// order stands for slot order.
/// </remarks>
public sealed class CombatCreatureGrid
{
    private readonly CombatantState?[] cells =
        new CombatantState?[CombatArenaState.SerializedLength];

    private CombatCreatureGrid()
    {
    }

    public static CombatCreatureGrid Build(
        IEnumerable<CombatantState> combatants)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        var grid = new CombatCreatureGrid();
        foreach (var combatant in combatants)
        {
            if (!OccupiesArena(combatant))
            {
                continue;
            }
            foreach (var tile in GetFootprint(
                         combatant,
                         combatant.Position))
            {
                // The source writes every footprint tile unchecked;
                // placement and movement keep footprints on the arena,
                // so an off-arena tile is skipped rather than wrapped.
                if (IsOnArena(tile.X, tile.Y))
                {
                    grid.cells[ToIndex(tile.X, tile.Y)] = combatant;
                }
            }
        }
        return grid;
    }

    /// <summary>
    /// Whether the creature has an icon on the arena (a nonzero source
    /// <c>arenaLoc.size</c>).
    /// </summary>
    public static bool OccupiesArena(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return combatant.IsInPlay ||
            combatant.Character.Status == CreatureStatus.Exploded;
    }

    /// <summary>
    /// The icon size used for the footprint: the low three bits of the
    /// icon dimensions (combatst.pas:772), with the port's documented
    /// normalization of zero to one cell.
    /// </summary>
    public static byte GetIconSize(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var size = (byte)(
            combatant.Character.Appearance.IconDimensions & 0x07);
        return size == 0 ? (byte)1 : size;
    }

    /// <summary>
    /// cbtmap.pas:153-161 GetIconTileDelta over tiles 0-3 for the
    /// creature's icon size, anchored at <paramref name="origin"/>.
    /// </summary>
    public static IReadOnlyList<GridPoint> GetFootprint(
        CombatantState combatant,
        CombatPosition origin) =>
        GridIconFootprint.GetTiles(
            new(origin.X, origin.Y),
            GetIconSize(combatant));

    /// <summary>
    /// cbtmap.pas:249-258 GetArenaContents (creature half): the creature
    /// covering the cell, or null off the arena or on an empty cell.
    /// </summary>
    public CombatantState? GetOccupant(int x, int y) =>
        IsOnArena(x, y) ? cells[ToIndex(x, y)] : null;

    public CombatantState? GetOccupant(CombatPosition position) =>
        GetOccupant(position.X, position.Y);

    public static bool IsOnArena(int x, int y) =>
        x is >= 0 and <= CombatPosition.MaximumX &&
        y is >= 0 and <= CombatPosition.MaximumY;

    private static int ToIndex(int x, int y) =>
        y * CombatArenaState.Width + x;
}
