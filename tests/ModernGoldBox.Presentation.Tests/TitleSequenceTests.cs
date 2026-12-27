namespace ModernGoldBox.Presentation.Tests;

// DKK intro.pas:DelayOrKey (22-29), Introduction (63-93) and Credits (41-60): the sequence both games run.
public sealed class TitleSequenceTests
{
    private static (TitleSequence Sequence, IndexedCanvas Canvas, List<string> Drawn) Start(params double[] seconds)
    {
        var drawn = new List<string>();
        var canvas = new IndexedCanvas(320, 200);
        var sequence = new TitleSequence(
            seconds.Select((held, index) => new TitleScreen(held, _ => drawn.Add($"screen {index + 1}"))).ToArray(),
            _ => drawn.Add("credits"));
        sequence.Start(canvas);
        return (sequence, canvas, drawn);
    }

    [Fact]
    public void EachScreenIsHeldForItsTimeAndTheCreditsFollow()
    {
        var (sequence, canvas, drawn) = Start(5, 10);

        sequence.Advance(canvas, 4_999, false);
        Assert.Equal(["screen 1"], drawn);
        sequence.Advance(canvas, 1, false);
        sequence.Advance(canvas, 9_999, false);
        Assert.Equal(["screen 1", "screen 2"], drawn);
        sequence.Advance(canvas, 1, false);

        Assert.Equal(["screen 1", "screen 2", "credits"], drawn);
        Assert.Equal(TitleStep.Credits, sequence.Step);
    }

    [Fact]
    public void AKeyDuringAScreenSkipsToTheCredits()
    {
        var (sequence, canvas, drawn) = Start(5, 10);

        Assert.False(sequence.Advance(canvas, 100, true));

        Assert.Equal(["screen 1", "credits"], drawn);
    }

    [Fact]
    public void TheCreditsWaitForAKeyAndThenTheSequenceIsOver()
    {
        var (sequence, canvas, _) = Start(5);
        sequence.Advance(canvas, 100, true);
        canvas.Fill(0, 0, 8, 8, 9);

        Assert.False(sequence.Advance(canvas, 600_000, false));
        Assert.True(sequence.Advance(canvas, 16, true));

        Assert.Equal(TitleStep.Done, sequence.Step);
        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void StartingAgainBeginsWithTheFirstScreen()
    {
        var (sequence, canvas, drawn) = Start(5);
        sequence.Advance(canvas, 100, true);
        sequence.Advance(canvas, 16, true);

        sequence.Start(canvas);

        Assert.Equal(TitleStep.Screens, sequence.Step);
        Assert.Equal("screen 1", drawn[^1]);
    }
}
