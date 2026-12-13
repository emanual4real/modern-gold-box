using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// charhlp.pas:1048-1243 CombatAnimateMovingIcon.
/// </summary>
public sealed class CombatMovingIconAnimationTests
{
    // Lines 1098-1111: the path has 3 x max(|dx|, |dy|) third-cell steps
    // N; stepIndex ends at N + 1 and count = N - 1, so a flight under two
    // counted steps (the same cell) draws nothing.
    [Fact]
    public void SameCellDrawsNothing()
    {
        var plan = CombatMovingIconAnimation.Plan(
            new(12, 8), new(12, 8), 2, 20, 10, 5);

        Assert.Empty(plan.Frames);
        Assert.Equal(0, plan.Seconds);
        Assert.Equal((10, 5), (plan.FinalOriginX, plan.FinalOriginY));
    }

    // With both ends in view the view stays (lines 1127-1131, ScrollView
    // of its own centre); the forward walk blits count = N - 1 steps
    // (lines 1141-1172) and the last blit lands on the target (lines
    // 1231-1237): N blits of `pace` ms, cycling the frames. Every pair of
    // cells in one 7x7 view.
    [Fact]
    public void InViewFlightBlitsEveryThirdCellStep()
    {
        const int originX = 10;
        const int originY = 5;
        const byte pace = 30;
        const byte frameCount = 4;
        for (var sy = originY; sy < originY + 7; sy++)
        for (var sx = originX; sx < originX + 7; sx++)
        for (var ey = originY; ey < originY + 7; ey++)
        for (var ex = originX; ex < originX + 7; ex++)
        {
            var plan = CombatMovingIconAnimation.Plan(
                new(sx, sy), new(ex, ey), frameCount, pace, originX, originY);
            var steps = 3 * Math.Max(Math.Abs(ex - sx), Math.Abs(ey - sy));

            Assert.Equal(steps, plan.Frames.Count);
            Assert.Equal((originX, originY), (plan.FinalOriginX, plan.FinalOriginY));
            if (steps == 0)
            {
                continue;
            }
            Assert.Equal(steps * pace / 1000.0, plan.Seconds, 9);
            var previous = ((sx - originX) * 3, (sy - originY) * 3);
            for (var index = 0; index < plan.Frames.Count; index++)
            {
                var frame = plan.Frames[index];
                Assert.Equal((originX, originY), (frame.ViewOriginX, frame.ViewOriginY));
                Assert.Equal(pace, frame.DelayMilliseconds);
                Assert.Equal(index % frameCount, frame.Frame);
                Assert.InRange(Math.Abs(frame.PixelX - previous.Item1), 0, 1);
                Assert.InRange(Math.Abs(frame.PixelY - previous.Item2), 0, 1);
                previous = (frame.PixelX, frame.PixelY);
            }
            Assert.Equal(
                ((ex - originX) * 3, (ey - originY) * 3),
                (plan.Frames[^1].PixelX, plan.Frames[^1].PixelY));
        }
    }

    // Lines 1114-1120: an end out of view within 6 cells centres the view
    // between them first: (10,10)-(14,12) centres on (12,11), origin (9,8).
    [Fact]
    public void NearFlightOutOfViewCentresBetweenTheEnds()
    {
        var plan = CombatMovingIconAnimation.Plan(
            new(10, 10), new(14, 12), 2, 10, 0, 0);

        Assert.Equal(12, plan.Frames.Count);
        Assert.All(plan.Frames, frame =>
            Assert.Equal((9, 8), (frame.ViewOriginX, frame.ViewOriginY)));
        Assert.Equal((9, 8), (plan.FinalOriginX, plan.FinalOriginY));
        Assert.Equal((15, 12), (plan.Frames[^1].PixelX, plan.Frames[^1].PixelY));
    }

    // Lines 1121-1124 and 1173-1227: (3,3) to (20,3) from origin (0,0).
    // N = 51, count = 50. The first pass blits pixels 10 to 19 and stops
    // past 18 (10 blits). ScrollView(20, 3, 255) moves the origin to
    // (17,0); the walk back from pixel 9 leaves at step 41 with startX 17.
    // The next pass blits steps 41-49 (pixels 1 to 9), then the final blit
    // on the target's pixel 9: 20 blits, 200 ms at pace 10.
    [Fact]
    public void FarFlightFollowsTheIconAndFinishesOnTheTarget()
    {
        var plan = CombatMovingIconAnimation.Plan(
            new(3, 3), new(20, 3), 2, 10, 0, 0);

        Assert.Equal(20, plan.Frames.Count);
        Assert.Equal(0.2, plan.Seconds, 9);
        Assert.Equal(
            Enumerable.Range(10, 10),
            plan.Frames.Take(10).Select(frame => frame.PixelX));
        Assert.All(plan.Frames.Take(10), frame =>
            Assert.Equal((0, 0), (frame.ViewOriginX, frame.ViewOriginY)));
        Assert.Equal(
            [.. Enumerable.Range(1, 9), 9],
            plan.Frames.Skip(10).Select(frame => frame.PixelX));
        Assert.All(plan.Frames.Skip(10), frame =>
            Assert.Equal((17, 0), (frame.ViewOriginX, frame.ViewOriginY)));
        Assert.All(plan.Frames, frame => Assert.Equal(9, frame.PixelY));
        Assert.Equal((17, 0), (plan.FinalOriginX, plan.FinalOriginY));
    }

    // SOURCE DEFECT: the walk back stops on step 29 without counting it,
    // but the next pass applies step 29 again, so the icon starts one
    // y-step high and leaves the top of the view (pixel y -1). The walk
    // back rebuilds the same state each time, so the original never ends.
    // The port detects the repeated pass and ends with the final blit on
    // the target.
    [Fact]
    public void RepeatingPassEndsOnTheTargetInsteadOfLoopingForever()
    {
        var plan = CombatMovingIconAnimation.Plan(
            new(16, 4), new(0, 0), 2, 20, 0, 0);

        var last = plan.Frames[^1];
        Assert.Equal((0, 0, 0, 0), (last.ViewOriginX, last.ViewOriginY, last.PixelX, last.PixelY));
        Assert.Equal((0, 0), (plan.FinalOriginX, plan.FinalOriginY));
    }

    // Any flight ends with its last blit on the target, inside the view it
    // leaves, and every blit waits `pace`.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(20, 9)]
    [InlineData(43, 18)]
    public void EveryFlightFinishesOnTheTarget(int originX, int originY)
    {
        for (var sy = 0; sy <= CombatPosition.MaximumY; sy += 4)
        for (var sx = 0; sx <= CombatPosition.MaximumX; sx += 4)
        for (var ey = 0; ey <= CombatPosition.MaximumY; ey += 3)
        for (var ex = 0; ex <= CombatPosition.MaximumX; ex += 5)
        {
            if (sx == ex && sy == ey)
            {
                continue;
            }
            var plan = CombatMovingIconAnimation.Plan(
                new(sx, sy), new(ex, ey), 2, 20, originX, originY);
            var last = plan.Frames[^1];

            Assert.Equal(
                ((ex - plan.FinalOriginX) * 3, (ey - plan.FinalOriginY) * 3),
                (last.PixelX, last.PixelY));
            Assert.InRange(ex - plan.FinalOriginX, 0, 6);
            Assert.InRange(ey - plan.FinalOriginY, 0, 6);
            Assert.All(plan.Frames, frame => Assert.Equal(20, frame.DelayMilliseconds));
        }
    }
}
