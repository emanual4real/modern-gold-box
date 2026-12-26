using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class PausableStepsTests
{
    [Fact]
    public void APauseDeepInsideAStepStopsThereAndGoesOnFromThere()
    {
        List<string> log = [];
        PausableSteps? steps = null;

        IEnumerable<bool> Turns()
        {
            Strike();
            log.Add("turn over");
            yield return false;
        }

        void Strike()
        {
            log.Add("message");
            steps!.Pause();
            log.Add("damage");
        }

        using var run = steps = new PausableSteps(Turns());

        Assert.True(steps.MoveNext());
        Assert.True(steps.Paused);
        Assert.Equal(["message"], log);

        Assert.True(steps.MoveNext());
        Assert.False(steps.Paused);
        Assert.Equal(["message", "damage", "turn over"], log);

        Assert.False(steps.MoveNext());
        Assert.False(steps.MoveNext());
    }

    [Fact]
    public void APauseFromTheCallerDoesNothing()
    {
        using var steps = new PausableSteps([false]);

        steps.Pause();

        Assert.False(steps.Paused);
        Assert.True(steps.MoveNext());
    }

    [Fact]
    public void AFailureInsideAStepReachesTheCaller()
    {
        static IEnumerable<bool> Failing()
        {
            yield return false;
            throw new InvalidOperationException("broken");
        }

        using var steps = new PausableSteps(Failing());
        Assert.True(steps.MoveNext());

        Assert.Equal("broken", Assert.Throws<InvalidOperationException>(() => steps.MoveNext()).Message);
        Assert.False(steps.MoveNext());
    }

    [Fact]
    public void DisposingAStoppedRunUnwindsIt()
    {
        var unwound = false;

        IEnumerable<bool> Forever()
        {
            try
            {
                while (true)
                {
                    yield return false;
                }
            }
            finally
            {
                unwound = true;
            }
        }

        var steps = new PausableSteps(Forever());
        steps.MoveNext();

        steps.Dispose();

        Assert.True(unwound);
        Assert.False(steps.MoveNext());
    }
}
