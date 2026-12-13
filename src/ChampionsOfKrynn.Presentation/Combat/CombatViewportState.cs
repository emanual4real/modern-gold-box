using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatViewportState
{
    public const int ViewSize = 7;
    public const int ViewCenter = 3;

    public int OriginX { get; private set; }

    public int OriginY { get; private set; }

    public bool Initialized { get; private set; }

    public void Reset() =>
        Initialized = false;

    public bool Initialize(
        CombatPosition center)
    {
        OriginX = Math.Clamp(
            center.X - ViewCenter,
            0,
            CombatPosition.MaximumX -
            ViewCenter * 2);
        OriginY = Math.Clamp(
            center.Y - ViewCenter,
            0,
            CombatPosition.MaximumY -
            ViewCenter * 2);
        Initialized = true;
        return true;
    }

    /// <summary>
    /// cbtmap.pas:331-384 BuildViewBuffer, as ScrollView calls it: a target
    /// within <paramref name="delta"/> cells of the view centre on both
    /// axes leaves the view (returns false); otherwise each axis whose
    /// coordinate lies outside that box moves its centre toward the target,
    /// kept 3 cells inside the arena, and the view is rebuilt (returns
    /// true). A delta of 255 tests a box of 0 and always rebuilds.
    /// </summary>
    public bool ScrollTo(
        CombatPosition target,
        byte delta = 3)
    {
        if (!Initialized)
        {
            Initialize(target);
            return true;
        }
        var centerX = OriginX + ViewCenter;
        var centerY = OriginY + ViewCenter;
        var effectiveDelta =
            delta == byte.MaxValue
                ? 0
                : delta;
        var minimumX = centerX - effectiveDelta;
        var maximumX = centerX + effectiveDelta;
        var minimumY = centerY - effectiveDelta;
        var maximumY = centerY + effectiveDelta;
        if (delta != byte.MaxValue &&
            target.X >= minimumX &&
            target.X <= maximumX &&
            target.Y >= minimumY &&
            target.Y <= maximumY)
        {
            return false;
        }
        // Lines 359-366: only an axis outside the box moves.
        if (target.X < minimumX)
        {
            while (target.X < centerX &&
                   centerX > ViewCenter)
            {
                centerX--;
            }
        }
        else if (target.X > maximumX)
        {
            while (target.X > centerX &&
                   centerX < CombatPosition.MaximumX -
                       ViewCenter)
            {
                centerX++;
            }
        }
        if (target.Y < minimumY)
        {
            while (target.Y < centerY &&
                   centerY > ViewCenter)
            {
                centerY--;
            }
        }
        else if (target.Y > maximumY)
        {
            while (target.Y > centerY &&
                   centerY < CombatPosition.MaximumY -
                       ViewCenter)
            {
                centerY++;
            }
        }
        OriginX = centerX - ViewCenter;
        OriginY = centerY - ViewCenter;
        return true;
    }

    /// <summary>
    /// Shows the view with its upper-left cell at the given arena cell, as
    /// a recorded animation frame left it.
    /// </summary>
    public void ShowOrigin(int originX, int originY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(originX);
        ArgumentOutOfRangeException.ThrowIfNegative(originY);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            originX,
            CombatPosition.MaximumX - ViewCenter * 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            originY,
            CombatPosition.MaximumY - ViewCenter * 2);
        OriginX = originX;
        OriginY = originY;
        Initialized = true;
    }

    /// <summary>
    /// cbtmap.pas ViewCoordsValid: a view cell inside the 7x7 view.
    /// </summary>
    public static bool ViewCoordsValid(int x, int y) =>
        x >= 0 && x < ViewSize && y >= 0 && y < ViewSize;

    public bool Contains(
        CombatPosition position) =>
        Initialized &&
        position.X >= OriginX &&
        position.X < OriginX + ViewSize &&
        position.Y >= OriginY &&
        position.Y < OriginY + ViewSize;

    public (int X, int Y)? ToView(
        CombatPosition position)
    {
        if (!Contains(position))
        {
            return null;
        }
        return (
            position.X - OriginX,
            position.Y - OriginY);
    }

    public bool CombatIconVisible(
        CombatPosition position,
        byte iconSize,
        bool requireWholeIcon)
    {
        if (!Initialized || iconSize == 0)
        {
            return false;
        }
        var tiles = GridIconFootprint.GetTiles(
            new(position.X, position.Y),
            iconSize);
        return requireWholeIcon
            ? tiles.All(tile =>
                Contains(new(tile.X, tile.Y)))
            : tiles.Any(tile =>
                Contains(new(tile.X, tile.Y)));
    }
}
