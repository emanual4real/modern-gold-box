using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The question-and-answer loop of camp.pas:141-169 RuleBookCheck, driven
/// one reply at a time.
/// </summary>
public sealed class RuleBookPromptSession
{
    private readonly IRandom random;
    private int attempt;

    public RuleBookPromptSession(IRandom random)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
    }

    public RuleBookQuestion? Question { get; private set; }

    public bool Complete { get; private set; }

    public bool Succeeded { get; private set; }

    public int AttemptsRemaining =>
        Complete ? 0 : 4 - attempt;

    public void Start()
    {
        if (Question is not null)
        {
            throw new InvalidOperationException(
                "The rule-book prompt is already active.");
        }

        Complete = false;
        Succeeded = false;
        // camp.pas:143-145: attempts starts at 0 and is incremented at
        // the top of the loop; this counts the first try as 1.
        attempt = 1;
        // camp.pas:144: wordIndex := Random(25) + 1, picked once before
        // the loop, so all three tries ask the same question.
        // SOURCE DEFECT: camp.pas:144 Random(25) + 1 never reaches the
        // gdconsts.pas:222-235 journal questions 26-39, so the journal
        // label of camp.pas:160-162 is never shown.
        Question = RuleBookTable.GetQuestion(
            random.Next(1, RuleBookTable.ReachableQuestionCount));
    }

    public void Submit(string? reply)
    {
        if (Complete || Question is null)
        {
            throw new InvalidOperationException(
                "No rule-book prompt is active.");
        }

        // camp.pas:164 reads the reply with TextRend.readString, which
        // upper-cases it (textrend.pas:444-445); camp.pas:165 compares it
        // with the decoded answer.
        if (ReadStringReply.UpCase(reply) == Question.Answer)
        {
            Succeeded = true;
            Complete = true;
            Question = null;
            return;
        }

        // camp.pas:165: until (attempts = 3) or (reply = correctAnswer).
        if (attempt == 3)
        {
            Complete = true;
            Question = null;
            return;
        }

        attempt++;
    }

    public void Cancel()
    {
        Question = null;
        Complete = true;
        Succeeded = false;
        attempt = 0;
    }
}
