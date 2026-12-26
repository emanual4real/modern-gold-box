namespace ModernGoldBox.Core.Combat;

/// <summary>
/// charhlp.pas:1048-1243 CombatAnimateMovingIcon: the missile or spell
/// bolt that flies from one arena cell to another, with the view scrolls it
/// makes on the way, the same in CoK and DKK. The result lists every blit with its delay, so a
/// renderer can replay it and a test can total its time.
/// </summary>
public static class CombatMovingIconAnimation
{
    /// <summary>The steps array, charhlp.pas:1051 (0..147).</summary>
    private const int StepCapacity = 148;

    /// <summary>The last in-view position in thirds of a cell.</summary>
    private const int LastPixel = 18;

    private const int MaximumPasses = 64;

    /// <summary>PathFind has no range; this one exceeds any arena line.</summary>
    private const int UnlimitedRange = 1000;

    /// <param name="start">The attacker's cell.</param>
    /// <param name="end">The target's cell.</param>
    /// <param name="frameCount">The frames the icon cycles through.</param>
    /// <param name="pace">The Delay after each blit, in milliseconds.</param>
    /// <param name="originX">The view's left column before the flight.</param>
    /// <param name="originY">The view's top row before the flight.</param>
    public static CombatMovingIconPlan Plan(
        GridPoint start,
        GridPoint end,
        byte frameCount,
        byte pace,
        int originX,
        int originY)
    {
        var view = new View { OriginX = originX, OriginY = originY };

        // Lines 1098-1110: a path at three steps per cell; the call that
        // ends it records CENTER, and unused entries hold 8 (CENTER).
        var points = GridLineWalker.Walk(
            new(start.X * 3, start.Y * 3),
            new(end.X * 3, end.Y * 3),
            UnlimitedRange,
            0,
            _ => 0).Points;
        var steps = new (int X, int Y)[StepCapacity];
        for (var index = 1; index < points.Count; index++)
        {
            steps[index - 1] = (
                points[index].X - points[index - 1].X,
                points[index].Y - points[index - 1].Y);
        }
        var stepCount = points.Count;
        var count = stepCount - 2;
        var frames = new List<CombatMovingIconFrame>();
        if (count < 2 || stepCount < 2)
        {
            // Line 1111: a flight under two steps draws nothing.
            return new(frames, originX, originY);
        }

        int startX = start.X, startY = start.Y;
        int endX = end.X, endY = end.Y;
        var dirX = endX - startX;
        var dirY = endY - startY;
        bool lastPass;
        int camX, camY;
        // Lines 1114-1130.
        if (!CombatScroll.ViewCoordsValid(
                startX - view.OriginX,
                startY - view.OriginY) ||
            !CombatScroll.ViewCoordsValid(
                endX - view.OriginX,
                endY - view.OriginY))
        {
            if (Math.Abs(dirX) <= 6 && Math.Abs(dirY) <= 6)
            {
                lastPass = true;
                camX = startX + dirX / 2;
                camY = startY + dirY / 2;
            }
            else
            {
                lastPass = false;
                camX = view.OriginX + 3;
                camY = view.OriginY + 3;
            }
        }
        else
        {
            lastPass = true;
            camX = view.OriginX + 3;
            camY = view.OriginY + 3;
        }
        view.ScrollTo(camX, camY, byte.MaxValue);

        var stepIndex = 0;
        var accX = 0;
        var accY = 0;
        byte frame = 0;
        var passes = 0;
        var passStates = new HashSet<(int, int, int, int, int, int, int)>();
        do
        {
            if (++passes > MaximumPasses)
            {
                throw new InvalidOperationException(
                    "The moving icon did not reach its target.");
            }
            if (!passStates.Add((
                    startX, startY, accX, accY, stepIndex,
                    view.OriginX, view.OriginY)))
            {
                // DECIDED (user, 2026-12-23, Keep; CH-D7): the walk back (lines 1193-1226) stops on
                // step k without counting it, leaving the icon at path
                // point k + 1, but the next pass applies step k again. The
                // one-step slip can carry the icon out of view once more;
                // the walk back then rebuilds the same state and the
                // original loops forever (e.g. (16,4) to (0,0) from view
                // origin (0,0)). This port ends such a flight with the
                // final blit on the target instead of hanging.
                frames.Add(FinalBlit(view, endX, endY, frame, pace));
                break;
            }
            // Lines 1136-1172: walk forward, one blit per step.
            var pixX = (startX - view.OriginX) * 3 + accX;
            var pixY = (startY - view.OriginY) * 3 + accY;
            var stopPath = false;
            do
            {
                var (stepX, stepY) = Step(steps, stepIndex);
                pixX += stepX;
                pixY += stepY;
                if (pace > 0 || pixX % 3 == 0 || pixY % 3 == 0)
                {
                    frames.Add(new(
                        view.OriginX,
                        view.OriginY,
                        pixX,
                        pixY,
                        frame,
                        pace));
                    frame++;
                    if (frame >= frameCount)
                    {
                        frame = 0;
                    }
                }
                stepIndex++;
                if (OutOfView(pixX, pixY))
                {
                    stopPath = true;
                }
                if (!stopPath && stepIndex < count)
                {
                    accX += stepX;
                    accY += stepY;
                    if (Math.Abs(accX) == 3)
                    {
                        startX += Math.Sign(accX);
                        camX += Math.Sign(accX);
                        accX = 0;
                    }
                    if (Math.Abs(accY) == 3)
                    {
                        startY += Math.Sign(accY);
                        camY += Math.Sign(accY);
                        accY = 0;
                    }
                }
            }
            while (!(stepIndex >= count || stopPath));

            if (stepIndex < count)
            {
                // Lines 1173-1227: the icon left the view. Scroll to the
                // target and walk back, without drawing, to where the path
                // enters this view; the next pass draws from there.
                var backX = 0;
                var backY = 0;
                accY = 0;
                accX = 0;
                startX = endX;
                startY = endY;
                if (endX + 3 > 49)
                {
                    backX = endX - 49;
                }
                else if (endX < 3)
                {
                    backX = 3 - endX;
                }
                if (endY + 3 > 24)
                {
                    backY = endY - 24;
                }
                else if (endY < 3)
                {
                    backY = 3 - endY;
                }
                camX = endX + backX;
                camY = endY + backY;
                view.ScrollTo(camX, camY, byte.MaxValue);
                pixX = (endX - view.OriginX) * 3;
                pixY = (endY - view.OriginY) * 3;
                stepIndex = count;
                stopPath = false;
                do
                {
                    var (forwardX, forwardY) = Step(steps, stepIndex);
                    var stepX = -forwardX;
                    var stepY = -forwardY;
                    pixX += stepX;
                    pixY += stepY;
                    if (pixX > LastPixel)
                    {
                        startX = view.OriginX + 6;
                    }
                    else if (pixX < 0)
                    {
                        startX = view.OriginX;
                    }
                    if (pixY > LastPixel)
                    {
                        startY = view.OriginY + 6;
                    }
                    else if (pixY < 0)
                    {
                        startY = view.OriginY;
                    }
                    if (OutOfView(pixX, pixY))
                    {
                        stopPath = true;
                    }
                    if (!stopPath)
                    {
                        accX += stepX;
                        accY += stepY;
                        if (Math.Abs(accX) == 3)
                        {
                            startX += Math.Sign(accX);
                            camX += Math.Sign(accX);
                            accX = 0;
                        }
                        if (Math.Abs(accY) == 3)
                        {
                            startY += Math.Sign(accY);
                            camY += Math.Sign(accY);
                            accY = 0;
                        }
                        if (stepIndex == 0)
                        {
                            // The Byte index would wrap past the array.
                            throw new InvalidOperationException(
                                "The moving icon's path never left the view.");
                        }
                        stepIndex--;
                    }
                }
                while (!stopPath);
            }
            else
            {
                // Lines 1228-1239: the last blit, on the target.
                lastPass = true;
                frames.Add(FinalBlit(view, endX, endY, frame, pace));
            }
        }
        while (!lastPass);
        return new(frames, view.OriginX, view.OriginY);
    }

    /// <summary>
    /// Lines 1228-1237: the last blit, on the target, scrolled into view
    /// first when it lies outside.
    /// </summary>
    private static CombatMovingIconFrame FinalBlit(
        View view,
        int endX,
        int endY,
        byte frame,
        byte pace)
    {
        if (!CombatScroll.ViewCoordsValid(
                endX - view.OriginX,
                endY - view.OriginY))
        {
            view.ScrollTo(endX, endY, 3);
        }
        return new(
            view.OriginX,
            view.OriginY,
            (endX - view.OriginX) * 3,
            (endY - view.OriginY) * 3,
            frame,
            pace);
    }

    private static (int X, int Y) Step(
        (int X, int Y)[] steps,
        int index) =>
        index < steps.Length ? steps[index] : (0, 0);

    private static bool OutOfView(int pixX, int pixY) =>
        pixX < 0 || pixX > LastPixel || pixY < 0 || pixY > LastPixel;

    // The view of the flight: an origin moved by cbtmap.pas:ScrollView, the fight's own view left as it is.
    private sealed class View
    {
        public int OriginX { get; set; }

        public int OriginY { get; set; }

        public void ScrollTo(int x, int y, byte delta) => (OriginX, OriginY) = CombatScroll.Toward(OriginX, OriginY, x, y, delta);
    }
}
