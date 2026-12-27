using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Core.Tests;

// camp.pas:RuleBookCheck (CoK 141-169, DKK 139-165): one question, up to three tries, the reply in upper case.
public sealed class CopyProtectionSessionTests
{
    private int chosen;

    private CopyProtectionSession<RuleBookQuestion> Started()
    {
        var session = new CopyProtectionSession<RuleBookQuestion>(() =>
        {
            chosen++;
            return new RuleBookQuestion(1, 2, "HEADING", "WORD");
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

    // copyprot.pas:55-82 (DKK; CoK 60-100): a fresh question after each wrong reply.
    [Fact]
    public void AFreshQuestionCanBeAskedAfterEachWrongReply()
    {
        var asked = 0;
        var session = new CopyProtectionSession<JournalQuestion>(() => new((byte)++asked, 1, 1, "WORD"), freshQuestionEachTry: true);
        session.Start();

        session.Submit("NO");
        session.Submit("NO");

        Assert.Equal(3, session.Question!.WordNumber);
        session.Submit("NO");
        Assert.True(session.Complete);
        Assert.False(session.Passed);
        Assert.Equal(3, asked);
    }
}
