using ModernGoldBox.Core.Camp;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class RuleBookCheckTests
{
    // gdconsts.pas:175-194 headEntries decoded by camp.pas:110-116.
    [Fact]
    public void DecodesAll19SourceHeadings()
    {
        string[] headings =
        [
            "INTRODUCTION", "BEFORE YOU PLAY", "GETTING STARTED QUICKLY",
            "USING MENUS", "BEGINNING TO PLAY", "VIEWING CHARACTERS",
            "CHARACTER STATUS", "MAGIC", "SPELLS", "CIVILIZATION",
            "ENCOUNTERS", "COMBAT", "ABILITY SCORES", "ALIGNMENT", "COMBAT",
            "MAGIC", "DIETIES", "SPELLS", "CHARTS",
        ];

        Assert.Equal(headings.Length, RuleBookTable.HeadingCount);
        for (var index = 0; index < headings.Length; index++)
        {
            Assert.Equal(headings[index], RuleBookTable.GetHeading(index + 1));
        }
    }

    // gdconsts.pas:196-235 wordEntries decoded by camp.pas:117-123 and
    // shown by camp.pas:149-162.
    [Theory]
    [InlineData(1, 4, 1, "INTRODUCTION", "OFFICIAL")]
    [InlineData(2, 7, 1, "BEFORE YOU PLAY", "YOUR")]
    [InlineData(3, 5, 1, "BEFORE YOU PLAY", "PROTECTION")]
    [InlineData(4, 6, 1, "GETTING STARTED QUICKLY", "DATA")]
    [InlineData(5, 9, 1, "GETTING STARTED QUICKLY", "LOAD")]
    [InlineData(6, 1, 1, "USING MENUS", "ALL")]
    [InlineData(7, 1, 1, "USING MENUS", "ALL")]
    [InlineData(8, 2, 2, "BEGINNING TO PLAY", "BEGIN")]
    [InlineData(9, 8, 2, "BEGINNING TO PLAY", "LOAD")]
    [InlineData(10, 7, 4, "VIEWING CHARACTERS", "SCREEN")]
    [InlineData(11, 1, 4, "CHARACTER STATUS", "OKAY")]
    [InlineData(12, 6, 4, "CHARACTER STATUS", "CHARACTER")]
    [InlineData(13, 1, 7, "MAGIC", "TO")]
    [InlineData(14, 8, 7, "MAGIC", "ACTIVE")]
    [InlineData(15, 6, 7, "MAGIC", "OPTIONS")]
    [InlineData(16, 5, 8, "SPELLS", "WHO")]
    [InlineData(17, 8, 8, "SPELLS", "THEM")]
    [InlineData(18, 6, 8, "SPELLS", "CAN")]
    [InlineData(19, 3, 8, "CIVILIZATION", "MANY")]
    [InlineData(20, 6, 8, "CIVILIZATION", "FOR")]
    [InlineData(21, 6, 8, "CIVILIZATION", "FOR")]
    [InlineData(22, 1, 9, "ENCOUNTERS", "WHEN")]
    [InlineData(23, 8, 9, "ENCOUNTERS", "NPCS")]
    [InlineData(24, 1, 10, "COMBAT", "IN")]
    [InlineData(25, 7, 10, "COMBAT", "ACTIVE")]
    public void EveryReachableRuleBookQuestionMatchesSource(
        int wordIndex,
        byte word,
        byte page,
        string heading,
        string answer)
    {
        var random = new SequenceRandom(wordIndex);
        RuleBookQuestion? asked = null;
        var check = new RuleBookCheck(
            random,
            question =>
            {
                asked = question;
                return question.Answer;
            });

        Assert.True(check.Verify());
        Assert.NotNull(asked);
        Assert.Equal(word, asked.WordNumber);
        Assert.Equal(page, asked.PageNumber);
        Assert.Equal(heading, asked.Heading);
        Assert.Equal(answer, asked.Answer);
        // camp.pas:157-159: questions 1-25 name the rule book.
        Assert.False(asked.Journal);
        Assert.Equal(1, random.Consumed);
    }

    [Theory]
    [InlineData(26, 1, 5, "ABILITY SCORES", "EVERY")]
    [InlineData(31, 9, 12, "COMBAT", "TACTICAL")]
    [InlineData(34, 4, 17, "DIETIES", "DAYS")]
    [InlineData(39, 7, 53, "CHARTS", "LISTING")]
    public void UnreachableQuestionsDecodeAsJournalQuestions(
        int wordIndex,
        byte word,
        byte page,
        string heading,
        string answer)
    {
        // SOURCE DEFECT: camp.pas:144 Random(25) + 1 never picks these;
        // camp.pas:160-162 would label them "journal".
        var question = RuleBookTable.GetQuestion(wordIndex);

        Assert.Equal(word, question.WordNumber);
        Assert.Equal(page, question.PageNumber);
        Assert.Equal(heading, question.Heading);
        Assert.Equal(answer, question.Answer);
        Assert.True(question.Journal);
    }

    [Fact]
    public void RejectsOutOfRangeIndexes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RuleBookTable.GetQuestion(0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RuleBookTable.GetQuestion(40));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RuleBookTable.GetHeading(0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RuleBookTable.GetHeading(20));
    }

    [Fact]
    public void AllThreeTriesAskTheSameQuestion()
    {
        // camp.pas:144 picks wordIndex once, before the repeat loop.
        var random = new SequenceRandom(10);
        var asked = new List<RuleBookQuestion>();
        var check = new RuleBookCheck(
            random,
            question =>
            {
                asked.Add(question);
                return asked.Count == 3 ? question.Answer : "WRONG";
            });

        Assert.True(check.Verify());
        Assert.Equal(3, asked.Count);
        Assert.All(asked, question => Assert.Same(asked[0], question));
        Assert.Equal(1, random.Consumed);
    }

    [Fact]
    public void FailsAfterThreeWrongReplies()
    {
        // camp.pas:165-169.
        var replies = 0;
        var check = new RuleBookCheck(
            new SequenceRandom(1),
            _ =>
            {
                replies++;
                return "WRONG";
            });

        Assert.False(check.Verify());
        Assert.Equal(3, replies);
    }

    [Fact]
    public void ReplyIsUpperCasedAsReadStringDoes()
    {
        // camp.pas:164 readString upper-cases the reply
        // (textrend.pas:444-445) before camp.pas:165 compares it.
        var check = new RuleBookCheck(
            new SequenceRandom(1),
            _ => "official");

        Assert.True(check.Verify());
    }

    [Fact]
    public void ReadStringUpCaseMapsOnlyLowercaseAsciiLetters()
    {
        Assert.Equal("NPCS 1{|}~", ReadStringReply.UpCase("npcs 1{|}~"));
        Assert.Equal(string.Empty, ReadStringReply.UpCase(null));
        Assert.True(ReadStringReply.Accepts(' '));
        Assert.True(ReadStringReply.Accepts('z'));
        Assert.False(ReadStringReply.Accepts('{'));
        Assert.False(ReadStringReply.Accepts('\b'));
    }

    [Fact]
    public void TenthSaveInvokesRuleBookCheckAndAcceptsDecodedAnswer()
    {
        // camp.pas:1161-1166: the tenth save runs RuleBookCheck.
        var random = new SequenceRandom(1);
        var asked = 0;
        var ruleBook = new RuleBookCheck(
            random,
            question =>
            {
                asked++;
                return question.Answer;
            });
        var session = new CampSession(
            new Party(
                [
                    new(
                        new CharacterIdentity(
                            new(1),
                            "Test",
                            Race.Human,
                            CharacterClass.Fighter,
                            0,
                            0),
                        new(),
                        new())
                ]));

        var commands = new CampCommandService(ruleBook);
        for (var count = 0; count < 9; count++)
        {
            Assert.True(commands.RegisterSave(session).Succeeded);
        }
        Assert.Equal(0, asked);

        Assert.True(commands.RegisterSave(session).Succeeded);
        Assert.Equal(1, asked);
        Assert.Equal(1, random.Consumed);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Consumed => index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            // camp.pas:144: Random(25) + 1.
            Assert.Equal(1, minimumInclusive);
            Assert.Equal(25, maximumInclusive);
            return values[index++];
        }
    }
}
