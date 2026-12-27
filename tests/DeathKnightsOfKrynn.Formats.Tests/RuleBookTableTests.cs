using DeathKnightsOfKrynn.Core.Camp;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from camp.pas (DKK) RuleBookCheck, 98-165, and gdconsts.pas copyProtectionData, 177-212.
public sealed class RuleBookTableTests
{
    private sealed class Sequence(params int[] values) : IRandom
    {
        private int next;

        public int Next(int minimumInclusive, int maximumInclusive) => values[next++ % values.Length];
    }

    private static CopyProtectionSession<RuleBookQuestion> Session(int heading, int word) => new(() => RuleBookTable.Choose(new Sequence(heading, word)));

    // The first row's heading is stored as 12 letters less 40 less 12: "INTRODUCTION"; its first word, on page 1, is "WELCOME".
    [Fact]
    public void TheFirstHeadingAndWordDecode()
    {
        var session = Session(0, 0);
        session.Start();
        Assert.Equal("INTRODUCTION", session.Question!.Heading);
        Assert.Equal("WELCOME", session.Question.Answer);
        Assert.Equal(1, session.Question.PageNumber);
        Assert.Equal(1, session.Question.WordNumber);
    }

    // Every heading and word the check can ask decodes to letters (and the spaces and punctuation of the book), never to control codes.
    [Fact]
    public void EveryQuestionDecodesToPrintableText()
    {
        for (var heading = 0; heading < 5; heading++)
        {
            for (var word = 0; word < 5; word++)
            {
                var session = Session(heading, word);
                session.Start();
                Assert.All(session.Question!.Heading + session.Question.Answer, letter => Assert.InRange(letter, ' ', '~'));
                Assert.NotEmpty(session.Question.Answer);
            }
        }
    }

    // camp.pas:164-165: the right word passes at once.
    [Fact]
    public void TheRightAnswerPasses()
    {
        var session = Session(0, 0);
        session.Start();
        session.Submit("WELCOME");
        Assert.True(session.Passed);
        Assert.True(session.Complete);
    }
}
