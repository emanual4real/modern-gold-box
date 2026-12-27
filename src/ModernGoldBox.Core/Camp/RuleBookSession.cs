namespace ModernGoldBox.Core.Camp;

/// <summary>
/// One question of camp.pas:RuleBookCheck: word <see cref="WordNumber"/> after <see cref="Heading"/> on page <see cref="PageNumber"/>.
/// <see cref="Journal"/> is true for CoK's gdconsts.pas:196-235 entries past 25, which CoK camp.pas:157-162 labels "journal".
/// </summary>
public sealed record RuleBookQuestion(byte WordNumber, byte PageNumber, string Heading, string Answer, bool Journal = false);

/// <summary>
/// The question-and-answer loop of camp.pas:RuleBookCheck (CoK 141-169, DKK 139-165), driven one reply at a time: one question, asked up
/// to three times. Each game's table picks the question.
/// </summary>
public sealed class RuleBookSession(Func<RuleBookQuestion> choose)
{
    public const int Attempts = 3;

    private readonly Func<RuleBookQuestion> choose = choose ?? throw new ArgumentNullException(nameof(choose));
    private int attempt;

    /// <summary>The question being asked, or null before <see cref="Start"/> and after the check ends.</summary>
    public RuleBookQuestion? Question { get; private set; }

    /// <summary>True when the check has ended: passed, three wrong replies, or cancelled.</summary>
    public bool Complete { get; private set; }

    /// <summary>True when a reply was right.</summary>
    public bool Passed { get; private set; }

    public int AttemptsRemaining => Complete ? 0 : Attempts + 1 - attempt;

    /// <summary>The question is picked once, before the first try.</summary>
    public void Start()
    {
        if (Question is not null)
        {
            throw new InvalidOperationException("The rule-book prompt is already active.");
        }

        Complete = false;
        Passed = false;
        attempt = 1;
        Question = choose();
    }

    /// <summary>The reply, in upper case as textrend.pas:ReadString returns it, against the answer.</summary>
    public void Submit(string? reply)
    {
        if (Question is null)
        {
            throw new InvalidOperationException("No rule-book prompt is active.");
        }

        Passed = ReadStringReply.UpCase(reply) == Question.Answer;
        if (Passed || attempt == Attempts)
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
        Passed = false;
        attempt = 0;
    }
}
