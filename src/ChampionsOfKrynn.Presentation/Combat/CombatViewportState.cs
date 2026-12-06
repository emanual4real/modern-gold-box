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
        if (delta != byte.MaxValue &&
            target.X >= centerX - effectiveDelta &&
            target.X <= centerX + effectiveDelta &&
            target.Y >= centerY - effectiveDelta &&
            target.Y <= centerY + effectiveDelta)
        {
            return false;
        }
        while (target.X < centerX &&
               centerX > ViewCenter)
        {
            centerX--;
        }
        while (target.X > centerX &&
               centerX < CombatPosition.MaximumX -
                   ViewCenter)
        {
            centerX++;
        }
        while (target.Y < centerY &&
               centerY > ViewCenter)
        {
            centerY--;
        }
        while (target.Y > centerY &&
               centerY < CombatPosition.MaximumY -
                   ViewCenter)
        {
            centerY++;
        }
        var changed =
            OriginX != centerX - ViewCenter ||
            OriginY != centerY - ViewCenter;
        OriginX = centerX - ViewCenter;
        OriginY = centerY - ViewCenter;
        return changed || delta == byte.MaxValue;
    }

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
