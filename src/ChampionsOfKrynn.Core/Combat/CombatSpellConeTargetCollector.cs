using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellConeTargetCollector
{
    private const int MaximumTargets = 30;
    private static readonly GridPoint[] DirectionSteps =
    [
        new(0, -1),
        new(1, -1),
        new(1, 0),
        new(1, 1),
        new(0, 1),
        new(-1, 1),
        new(-1, 0),
        new(-1, -1),
    ];
    private static readonly GridPoint[] FirstSideSteps =
    [
        new(-1, 0),
        new(0, -1),
        new(0, -1),
        new(1, 0),
        new(1, 0),
        new(0, 1),
        new(0, 1),
        new(-1, 0),
    ];
    private static readonly GridPoint[] SecondSideSteps =
    [
        new(1, 0),
        new(1, 0),
        new(0, 1),
        new(0, 1),
        new(-1, 0),
        new(-1, 0),
        new(0, -1),
        new(0, -1),
    ];

    public CombatSpellTargetCollectionResult Collect(
        CombatSession session,
        CombatantState caster,
        CombatPosition aimedCell,
        byte rays,
        byte reach)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var origin = caster.Position;
        var aimed = new GridPoint(aimedCell.X, aimedCell.Y);
        var initial = Walk(origin.X, origin.Y, aimed.X, aimed.Y);
        if (initial.Steps.Count == 0)
        {
            return new([], origin);
        }

        var doubledReach = unchecked((byte)(reach << 1));
        var endpoint = Extend(
            aimed,
            initial.Steps.Select(step => step.Direction).ToArray(),
            initial.DoubledDistance,
            doubledReach);
        var mainLine = session.WalkLine(
            origin,
            new(endpoint.X, endpoint.Y),
            reach);
        endpoint = mainLine.StoppedAt;
        var cells = Walk(
            origin.X,
            origin.Y,
            endpoint.X,
            endpoint.Y).Points;
        var targets = new CombatantState?[MaximumTargets + 1];
        var centerDirection = CollectMainLine(
            session,
            origin,
            cells,
            targets) ?? initial.Steps[^1].Direction;

        if (rays is > 1 and not 255)
        {
            var secondEndpoint = Clamp(Offset(
                endpoint,
                FirstSideSteps[(int)centerDirection]));
            var firstEndpoint = Clamp(Offset(
                endpoint,
                SecondSideSteps[(int)centerDirection]));
            CollectAlong(
                session,
                Walk(origin.X, origin.Y, firstEndpoint.X, firstEndpoint.Y).Points,
                targets);
            if (rays > 2)
            {
                CollectAlong(
                    session,
                    Walk(origin.X, origin.Y, secondEndpoint.X, secondEndpoint.Y).Points,
                    targets);
            }
        }

        if (rays == 255)
        {
            // SOURCE DEFECT: the three-cell area list overwrites the line
            // list but does not clear entries beyond its length.
            var areaTargets = session.CollectSpellTargets(
                new(endpoint.X, endpoint.Y),
                1,
                3,
                GridDirection.Any);
            for (var index = 0; index < areaTargets.Count &&
                 index < MaximumTargets; index++)
            {
                targets[index + 1] = areaTargets[index].Target;
            }
        }

        var collected = new List<CombatantState>();
        for (var index = 1; index <= MaximumTargets; index++)
        {
            if (targets[index] is not { } target)
            {
                break;
            }

            if (!ReferenceEquals(target, caster) &&
                collected.All(existing => !ReferenceEquals(existing, target)))
            {
                collected.Add(target);
            }
        }

        return new(
            collected,
            new(endpoint.X, endpoint.Y));
    }

    private static GridDirection? CollectMainLine(
        CombatSession session,
        CombatPosition origin,
        IReadOnlyList<GridPoint> points,
        CombatantState?[] targets)
    {
        var count = 0;
        var duplicateEncountered = false;
        GridDirection? centerDirection = null;
        foreach (var point in points.Skip(1))
        {
            var target = FindCombatantAt(session, point);
            if (target is null)
            {
                continue;
            }

            var stepToPoint = Walk(
                origin.X,
                origin.Y,
                point.X,
                point.Y).Steps;
            if (stepToPoint.Count > 0)
            {
                centerDirection = stepToPoint[^1].Direction;
            }

            if (targets.Skip(1).Take(count).Any(existing =>
                    ReferenceEquals(existing, target)))
            {
                // SOURCE DEFECT: found remains true, so every later main-line
                // creature is skipped after the first repeated footprint.
                duplicateEncountered = true;
                continue;
            }

            if (!duplicateEncountered && count < MaximumTargets)
            {
                targets[++count] = target;
            }
        }

        return centerDirection;
    }

    private static void CollectAlong(
        CombatSession session,
        IReadOnlyList<GridPoint> points,
        CombatantState?[] targets)
    {
        var count = targets
            .Skip(1)
            .TakeWhile(target => target is not null)
            .Count();
        foreach (var point in points.Skip(1))
        {
            var target = FindCombatantAt(session, point);
            if (target is null ||
                targets.Skip(1).Take(count).Any(existing => ReferenceEquals(existing, target)))
            {
                continue;
            }

            count++;
            if (count <= MaximumTargets)
            {
                targets[count] = target;
            }
        }
    }

    private static CombatantState? FindCombatantAt(
        CombatSession session,
        GridPoint point) =>
        session.Combatants.FirstOrDefault(candidate =>
            candidate.IsInPlay &&
            GridIconFootprint.GetTiles(
                new(candidate.Position.X, candidate.Position.Y),
                (byte)(candidate.Character.Appearance.IconDimensions & 0x7f))
                .Contains(point));

    private static GridPoint Extend(
        GridPoint aimed,
        GridDirection[] directions,
        int initialDistance,
        byte doubledReach)
    {
        var current = aimed;
        var distance = initialDistance;
        var directionIndex = 0;
        while (distance < doubledReach &&
               current.X > 0 &&
               current.X < CombatPosition.MaximumX &&
               current.Y > 0 &&
               current.Y < CombatPosition.MaximumY)
        {
            var direction = directions[directionIndex];
            distance += ((byte)direction & 1) == 0 ? 2 : 3;
            current = Offset(current, DirectionSteps[(int)direction]);
            directionIndex = directionIndex == directions.Length - 1
                ? 0
                : directionIndex + 1;
        }

        return current;
    }

    private static GridPoint Clamp(GridPoint point) =>
        new(
            Math.Clamp(point.X, 0, CombatPosition.MaximumX),
            Math.Clamp(point.Y, 0, CombatPosition.MaximumY));

    private static GridPoint Offset(GridPoint point, GridPoint offset) =>
        new(point.X + offset.X, point.Y + offset.Y);

    private static LineWalk Walk(int startX, int startY, int endX, int endY)
    {
        var current = new GridPoint(startX, startY);
        var points = new List<GridPoint> { current };
        var steps = new List<LineStep>();
        var deltaX = Math.Abs(endX - startX);
        var deltaY = Math.Abs(endY - startY);
        var stepX = Math.Sign(endX - startX);
        var stepY = Math.Sign(endY - startY);
        var error = 0;
        var distance = 0;
        while (current.X != endX || current.Y != endY)
        {
            var previous = current;
            if (deltaX >= deltaY)
            {
                if (current.X != endX)
                {
                    current = new(current.X + stepX, current.Y);
                    error += deltaY * 2;
                    distance += 2;
                    if (error >= deltaX)
                    {
                        error -= deltaX * 2;
                        current = new(current.X, current.Y + stepY);
                        distance++;
                    }
                }
            }
            else
            {
                if (current.Y != endY)
                {
                    current = new(current.X, current.Y + stepY);
                    error += deltaX * 2;
                    distance += 2;
                    if (error >= deltaY)
                    {
                        error -= deltaY * 2;
                        current = new(current.X + stepX, current.Y);
                        distance++;
                    }
                }
            }

            var direction = DirectionBetween(previous, current);
            steps.Add(new(current, direction));
            points.Add(current);
        }

        return new(points, steps, distance);
    }

    private static GridDirection DirectionBetween(GridPoint from, GridPoint to)
    {
        var step = new GridPoint(to.X - from.X, to.Y - from.Y);
        return (GridDirection)Array.IndexOf(DirectionSteps, step);
    }

    private sealed record LineStep(GridPoint Point, GridDirection Direction);
    private sealed record LineWalk(
        IReadOnlyList<GridPoint> Points,
        IReadOnlyList<LineStep> Steps,
        int DoubledDistance);
}
