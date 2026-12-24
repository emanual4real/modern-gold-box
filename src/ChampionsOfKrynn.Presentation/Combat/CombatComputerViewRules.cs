using ModernGoldBox.Core;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// How the combat view follows a computer-controlled creature
/// (combatai.pas CombatAiControl): its movement steps and its attacks.
/// </summary>
public static class CombatComputerViewRules
{
    /// <summary>
    /// One AI movement step. combatai.pas:443-445: the step is drawn
    /// (gfxEnabled) while GDVars.inRange is True, for a party-side
    /// creature, or for one with any tile of its icon in view before it
    /// moves. Then SetCreatureFacing
    /// (cbtmap.pas:427-430) scrolls to it, delta 3, unless its whole icon
    /// is in view, and CombatMoveCreature for a quick-fight creature
    /// (cbtacts.pas:416-428) first scrolls to the cell it leaves, delta 2,
    /// when the cell it enters is outside the view, then to the cell it
    /// enters, delta 3. Returns false when the step is not drawn and the
    /// view stays.
    /// </summary>
    /// <param name="staleInRange">
    /// GDVars.inRange as the step reads it: for a fleeing creature's steps
    /// (combatai.pas:499-503) the value an earlier AiMoveAttack pass left
    /// (<see cref="CombatEncounterAction.StaleInRange"/>); when True the
    /// step is drawn wherever the creature is. False for an approach
    /// step, whose pass cleared it (line 515).
    /// </param>
    public static bool ScrollForMove(
        CombatViewportState viewport,
        CombatPosition from,
        CombatPosition to,
        byte iconSize,
        bool partySide,
        bool staleInRange = false)
    {
        if (!ScrollForFacing(
                viewport,
                from,
                iconSize,
                partySide,
                staleInRange))
        {
            return false;
        }
        ScrollForStep(viewport, from, to);
        return true;
    }

    /// <summary>
    /// The part of <see cref="ScrollForMove"/> before the attacks of
    /// opportunity (combatai.pas:443-448): whether the step is drawn, and
    /// SetCreatureFacing's scroll to the creature, delta 3, unless its
    /// whole icon is in view.
    /// </summary>
    public static bool ScrollForFacing(
        CombatViewportState viewport,
        CombatPosition from,
        byte iconSize,
        bool partySide,
        bool staleInRange = false)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        if (!staleInRange &&
            !partySide &&
            !viewport.CombatIconVisible(
                from,
                iconSize,
                requireWholeIcon: false))
        {
            return false;
        }
        if (!viewport.CombatIconVisible(
                from,
                iconSize,
                requireWholeIcon: true))
        {
            viewport.ScrollTo(from, 3);
        }
        return true;
    }

    /// <summary>
    /// The part of <see cref="ScrollForMove"/> in CombatMoveCreature, after
    /// the attacks of opportunity (cbtacts.pas:416-425): to the cell left,
    /// delta 2, when the cell entered is outside the view, then to the
    /// cell entered, delta 3.
    /// </summary>
    public static void ScrollForStep(
        CombatViewportState viewport,
        CombatPosition from,
        CombatPosition to)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        if (!CombatViewportState.ViewCoordsValid(
                to.X - viewport.OriginX,
                to.Y - viewport.OriginY))
        {
            viewport.ScrollTo(from, 2);
        }
        viewport.ScrollTo(to, 3);
    }

    /// <summary>
    /// combatai.pas:558-560: before attacking (a sweep included), the view
    /// scrolls with delta 2 to the attacker's cell one step toward its
    /// target (ScrollView adds dirDeltaX/Y of DirTowardTarget,
    /// cbtmap.pas:393-395), whether or not the attacker was in view.
    /// </summary>
    public static void ScrollForAttack(
        CombatViewportState viewport,
        CombatPosition attacker,
        CombatPosition target)
    {
        ArgumentNullException.ThrowIfNull(viewport);
        var (stepX, stepY) = CombatPositionGeometry.DirectionToward(
                attacker,
                target) switch
            {
                GridDirection.North => (0, -1),
                GridDirection.NorthEast => (1, -1),
                GridDirection.East => (1, 0),
                GridDirection.SouthEast => (1, 1),
                GridDirection.South => (0, 1),
                GridDirection.SouthWest => (-1, 1),
                GridDirection.West => (-1, 0),
                _ => (-1, -1),
            };
        // BuildViewBuffer keeps the centre 3 cells inside the arena, so a
        // cell just off the edge scrolls the same as the edge cell.
        viewport.ScrollTo(
            new CombatPosition(
                Math.Clamp(
                    attacker.X + stepX,
                    0,
                    CombatPosition.MaximumX),
                Math.Clamp(
                    attacker.Y + stepY,
                    0,
                    CombatPosition.MaximumY)),
            2);
    }
}
