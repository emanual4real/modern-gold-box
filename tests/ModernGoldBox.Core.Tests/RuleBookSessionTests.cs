using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Core.Tests;

// camp.pas:RuleBookCheck (CoK 141-169, DKK 139-165): one question, up to three tries, the reply in upper case.
public sealed class RuleBookSessionTests
{
    private int chosen;

    private RuleBookSession Started()
    {
        var session = new RuleBookSession(() =>
        {
            chosen++;
            return new(1, 2, "HEADING", "WORD");
        });
        session.Start();
        return session;
    }

    [Theory]
    [InlineData("WORD")]
    [InlineData("word")]
    public void TheRightWordPassesAtOnce(string reply)
    {
        var session = Started();
        session.Submit(reply);
        Assert.True(session.Passed);
        Assert.True(session.Complete);
        Assert.Null(session.Question);
    }

    [Fact]
    public void TheSameQuestionIsAskedThreeTimesThenTheCheckFails()
    {
        var session = Started();
        session.Submit("NO");
        Assert.Equal(2, session.AttemptsRemaining);
        Assert.NotNull(session.Question);
        session.Submit("NO");
        session.Submit("NO");
        Assert.True(session.Complete);
        Assert.False(session.Passed);
        Assert.Equal(1, chosen);
    }

    [Fact]
    public void TheThirdTryCanPass()
    {
        var session = Started();
        session.Submit("NO");
        session.Submit(null);
        session.Submit("WORD");
        Assert.True(session.Passed);
    }

    [Fact]
    public void CancelEndsTheCheckWithoutPassing()
    {
        var session = Started();
        session.Cancel();
        Assert.True(session.Complete);
        Assert.False(session.Passed);
        Assert.Throws<InvalidOperationException>(() => session.Submit("WORD"));
    }
}
