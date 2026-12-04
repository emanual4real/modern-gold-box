using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CopyProtectionTableTests
{
    [Theory]
    [InlineData(1, 5, 1, 26, "WE")]
    [InlineData(2, 9, 2, 26, "KARL")]
    [InlineData(25, 2, 74, 40, "TALE")]
    [InlineData(26, 1, 1, 44, "HEY")]
    [InlineData(50, 2, 54, 48, "WHO")]
    public void DecodesSourceQuestionAndAnswer(
        int index,
        byte word,
        byte entry,
        byte page,
        string answer)
    {
        var question = CopyProtectionTable.GetQuestion(index);

        Assert.Equal(word, question.WordNumber);
        Assert.Equal(entry, question.EntryNumber);
        Assert.Equal(page, question.PageNumber);
        Assert.Equal(answer, question.Answer);
    }

    [Fact]
    public void DecodesAll50SourceEntries()
    {
        string[] answers =
        [
            "WE","KARL","AS","OF","SIR","AS","AM","HOW","PLAN","GENIUS",
            "OUT","ONCE","ABOUT","KEPT","FOUR","TO","JELEK","PARTY","POOR","LISTS",
            "ARMOR","RED","OGRES","CARAMON","TALE","HEY","CAN","DOORS","FOLKS","GOOD",
            "OVER","SCOUTS","HER","THROTL","WEIRD","DO","TOO","CITIES","GRAVE","SILVER",
            "BRAVE","BEER","ON","GUARD","WITH","TIME","MILES","BAD","STILL","WHO",
        ];

        Assert.Equal(50, answers.Length);
        for (var index = 0; index < 50; index++)
        {
            var question = CopyProtectionTable.GetQuestion(index + 1);
            Assert.Equal(answers[index], question.Answer);
        }
    }

    [Fact]
    public void RejectsOutOfRangeCodeIndex()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CopyProtectionTable.GetQuestion(0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CopyProtectionTable.GetQuestion(51));
    }

    [Fact]
    public void ChallengeUsesOnlyJournalEntriesAndThreeAttempts()
    {
        var random = new SequenceRandom(
            0, 1,
            0, 25);
        CopyProtectionQuestion? secondQuestion = null;
        var challenge = new DocumentationCopyProtectionChallenge(
            random,
            question =>
            {
                secondQuestion ??= question;
                if (secondQuestion == question)
                {
                    return "WRONG";
                }
                return question.Answer;
            });

        Assert.True(challenge.Verify());
        Assert.Equal(4, random.Consumed);
        Assert.All(challenge.ProtectionMark.Skip(1),
            mark => Assert.Equal(1, mark));
    }

    [Fact]
    public void ChallengePassesOnThirdWrongQuestionOnThirdAnswer()
    {
        var random = new SequenceRandom(
            0, 1,
            0, 2,
            0, 3);
        var call = 0;
        var challenge = new DocumentationCopyProtectionChallenge(
            random,
            question => ++call == 3 ? question.Answer : "WRONG");

        Assert.True(challenge.Verify());
        Assert.Equal(3, call);
        Assert.Equal(6, random.Consumed);
    }

    [Fact]
    public void ChallengeFailsAfterThreeAttemptsAndSetsAllWatermarkStages()
    {
        var random = new SequenceRandom(
            0, 1,
            0, 2,
            0, 3);
        var challenge = new DocumentationCopyProtectionChallenge(
            random,
            _ => "WRONG");

        Assert.False(challenge.Verify());
        Assert.Equal([0, 1, 1, 1, 1],
            challenge.ProtectionMark);
    }

    [Fact]
    public void TenthSaveInvokesRuleBookCheckAndAcceptsDecodedAnswer()
    {
        var random = new SequenceRandom(0, 1);
        var ruleBook = new RuleBookCheck(
            random,
            question => question.Answer);
        var session = new CampSession(
            new ChampionsOfKrynn.Core.Characters.Party(
                [
                    new(
                        new ChampionsOfKrynn.Core.Characters.CharacterIdentity(
                            new(1),
                            "Test",
                            ChampionsOfKrynn.Core.Characters.Race.Human,
                            ChampionsOfKrynn.Core.Characters.CharacterClass.Fighter,
                            0,
                            0),
                        new(),
                        new())
                ]));

        var result = new CampCommandService(ruleBook);
        for (var count = 0; count < 9; count++)
        {
            Assert.True(result.RegisterSave(session).Succeeded);
        }

        Assert.True(result.RegisterSave(session).Succeeded);
        Assert.Equal(2, random.Consumed);
        Assert.Equal([0, 1, 1, 1, 1],
            ruleBook.ProtectionMark);
    }

    [Fact]
    public void SourceRandomOneDefectLeavesTavernEntriesUnreachable()
    {
        // copyprot.pas:72-76: Random(1) always 0.
        var random = new SequenceRandom(0, 24);
        var codeIndex = -1;
        var challenge = new DocumentationCopyProtectionChallenge(
            random,
            question =>
            {
                codeIndex = question.EntryNumber;
                return question.Answer;
            });

        Assert.True(challenge.Verify());
        Assert.InRange(codeIndex, 1, 74);
        Assert.NotInRange(codeIndex, 75, byte.MaxValue);
        Assert.Equal(2, random.Consumed);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Consumed => index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
