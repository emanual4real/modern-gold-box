using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

// saveload.pas:LoadGame, lines 656-657, and SaveGame, lines 791-792:
// ClearBottomLine, the notice in LightGreen on row 24, then the work.
public sealed class PleaseWaitStepTests
{
    [Fact]
    public void NoticeTextsAreTheSourceStrings()
    {
        Assert.Equal("Loading...Please Wait", PleaseWaitStep.LoadingText);
        Assert.Equal("Saving...Please Wait", PleaseWaitStep.SavingText);
        Assert.Equal(10, PleaseWaitStep.TextColor);
    }

    [Fact]
    public void WorkWaitsUntilTheNoticeHasBeenShown()
    {
        var step = new PleaseWaitStep();
        var ran = false;

        step.Begin(PleaseWaitStep.LoadingText, () =>
        {
            ran = true;
        });

        Assert.False(ran);
        Assert.True(step.Pending);
        Assert.Equal(PleaseWaitStep.LoadingText, step.Text);

        Assert.True(step.RunPending());

        Assert.True(ran);
        Assert.False(step.Pending);
        Assert.Null(step.Text);
        Assert.False(step.RunPending());
    }

    [Fact]
    public void TheNoticeIsDownBeforeTheWorkRuns()
    {
        var step = new PleaseWaitStep();
        string? textDuringWork = "unset";

        step.Begin(PleaseWaitStep.SavingText, () =>
            textDuringWork = step.Text);
        step.RunPending();

        Assert.Null(textDuringWork);
    }

    [Fact]
    public void WorkCanQueueTheNextNotice()
    {
        var step = new PleaseWaitStep();

        step.Begin(PleaseWaitStep.SavingText, () =>
            step.Begin(PleaseWaitStep.LoadingText, () => { }));
        step.RunPending();

        Assert.Equal(PleaseWaitStep.LoadingText, step.Text);
    }

    [Fact]
    public void ASecondNoticeWhileOneWaitsIsRefused()
    {
        var step = new PleaseWaitStep();
        step.Begin(PleaseWaitStep.SavingText, () => { });

        Assert.Throws<InvalidOperationException>(() =>
            step.Begin(PleaseWaitStep.LoadingText, () => { }));
    }

    [Fact]
    public void ResetDropsTheWork()
    {
        var step = new PleaseWaitStep();
        var ran = false;
        step.Begin(PleaseWaitStep.SavingText, () => ran = true);

        step.Reset();

        Assert.False(step.Pending);
        Assert.Null(step.Text);
        Assert.False(step.RunPending());
        Assert.False(ran);
    }
}
