using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CopyProtectionTableTests
{
    // copyprot.pas:72-76 and gdconsts.pas:21-45: Random(1) forces source
    // group zero, so these 25 entries are the complete reachable journal domain.
    [Theory]
    [InlineData(1, 5, 1, 26, "WE")]
    [InlineData(2, 9, 2, 26, "KARL")]
    [InlineData(3, 7, 3, 26, "AS")]
    [InlineData(4, 9, 6, 26, "OF")]
    [InlineData(5, 2, 7, 27, "SIR")]
    [InlineData(6, 1, 8, 27, "AS")]
    [InlineData(7, 7, 12, 28, "AM")]
    [InlineData(8, 7, 14, 29, "HOW")]
    [InlineData(9, 2, 16, 29, "PLAN")]
    [InlineData(10, 7, 19, 30, "GENIUS")]
    [InlineData(11, 7, 20, 30, "OUT")]
    [InlineData(12, 6, 24, 31, "ONCE")]
    [InlineData(13, 4, 26, 31, "ABOUT")]
    [InlineData(14, 3, 28, 31, "KEPT")]
    [InlineData(15, 2, 29, 31, "FOUR")]
    [InlineData(16, 6, 30, 32, "TO")]
    [InlineData(17, 7, 33, 32, "JELEK")]
    [InlineData(18, 5, 35, 32, "PARTY")]
    [InlineData(19, 9, 36, 32, "POOR")]
    [InlineData(20, 4, 39, 33, "LISTS")]
    [InlineData(21, 4, 52, 35, "ARMOR")]
    [InlineData(22, 1, 57, 36, "RED")]
    [InlineData(23, 2, 66, 38, "OGRES")]
    [InlineData(24, 8, 67, 38, "CARAMON")]
    [InlineData(25, 2, 74, 40, "TALE")]
    public void EveryReachableJournalQuestionMatchesSource(
        int codeIndex,
        byte word,
        byte entry,
        byte page,
        string answer)
    {
        var random = new SequenceRandom(0, codeIndex);
        CopyProtectionQuestion? selected = null;
        var challenge = new DocumentationCopyProtectionChallenge(
            random,
            question =>
            {
                selected = question;
                return question.Answer;
            });

        Assert.True(challenge.Verify());
        Assert.NotNull(selected);
        Assert.Equal(word, selected.WordNumber);
        Assert.Equal(entry, selected.EntryNumber);
        Assert.Equal(page, selected.PageNumber);
        Assert.Equal(answer, selected.Answer);
        Assert.Equal(2, random.Consumed);
    }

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
        // SOURCE DEFECT: copyprot.pas:72-76 calls Random(1), which always
        // returns sourceGroup zero, making codeEntries 26-50 unreachable.
        for (var codeIndex = 1; codeIndex <= 25; codeIndex++)
        {
            var random = new SequenceRandom(0, codeIndex);
            CopyProtectionQuestion? selected = null;
            var challenge = new DocumentationCopyProtectionChallenge(
                random,
                question =>
                {
                    selected = question;
                    return question.Answer;
                });

            Assert.True(challenge.Verify());
            Assert.NotNull(selected);
            Assert.InRange(selected.PageNumber, 26, 40);
        }

        for (var codeIndex = 26; codeIndex <= 50; codeIndex++)
        {
            var tavern = CopyProtectionTable.GetQuestion(codeIndex);
            Assert.InRange(tavern.PageNumber, 44, 48);
            // SOURCE DEFECT: copyprot.pas never takes the else branch, so
            // these decoded tavern data remain outside the challenge domain.
        }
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
