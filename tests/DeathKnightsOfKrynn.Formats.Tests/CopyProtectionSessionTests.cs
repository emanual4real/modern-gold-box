using DeathKnightsOfKrynn.Core.Camp;
using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from copyprot.pas (DKK) CopyProtection, 33-89, and gdconsts.pas journalWords, 27-100.
public sealed class CopyProtectionSessionTests
{
    private sealed class Sequence(params int[] values) : IRandom
    {
        private int next;

        public int Next(int minimumInclusive, int maximumInclusive) => values[next++ % values.Length];
    }

    // Random(49) + 1: a draw of 0 asks row 1, which is page 33, entry 1, word 3: its letters 22,37,34,34,30 plus 40 plus 5 spell CROOK.
    [Fact]
    public void TheFirstRowDecodes()
    {
        var session = new CopyProtectionSession(new Sequence(0));
        session.Start();
        Assert.Equal("CROOK", session.Question!.Answer);
        Assert.Equal(33, session.Question.Page);
        Assert.Equal(1, session.Question.Entry);
        Assert.Equal(3, session.Question.WordNumber);
    }

    [Fact]
    public void EveryAskableRowDecodesToPrintableText()
    {
        for (var draw = 0; draw <= 48; draw++)
        {
            var session = new CopyProtectionSession(new Sequence(draw));
            session.Start();
            Assert.NotEmpty(session.Question!.Answer);
            Assert.All(session.Question.Answer, letter => Assert.InRange(letter, ' ', '~'));
        }
    }

    [Fact]
    public void ARightReplyPasses()
    {
        var session = new CopyProtectionSession(new Sequence(0));
        session.Start();
        session.Submit("CROOK");
        Assert.True(session.Passed);
        Assert.True(session.Complete);
    }

    // copyprot.pas:55-82: a fresh question after each wrong reply, and the check ends after the third.
    [Fact]
    public void ThreeWrongRepliesEndTheCheckWithAFreshQuestionEachTime()
    {
        var session = new CopyProtectionSession(new Sequence(0, 1, 2));
        session.Start();
        session.Submit("NO");
        Assert.Equal("WAVES", session.Question!.Answer);
        session.Submit("NO");
        Assert.False(session.Complete);
        session.Submit("NO");
        Assert.True(session.Complete);
        Assert.False(session.Passed);
    }
}
