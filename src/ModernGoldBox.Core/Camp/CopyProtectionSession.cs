namespace ModernGoldBox.Core.Camp;

/// <summary>A copy protection question: word <see cref="WordNumber"/> of a place in one of the game's booklets, on page <see cref="PageNumber"/>.</summary>
public abstract record CopyProtectionQuestion(byte WordNumber, byte PageNumber, string Answer);

/// <summary>
/// camp.pas:RuleBookCheck: the word after <see cref="Heading"/>. <see cref="Journal"/> is true for CoK's gdconsts.pas:196-235 entries past
/// 25, which CoK camp.pas:157-162 labels "journal".
/// </summary>
public sealed record RuleBookQuestion(byte WordNumber, byte PageNumber, string Heading, string Answer, bool Journal = false)
    : CopyProtectionQuestion(WordNumber, PageNumber, Answer);

/// <summary>copyprot.pas:CopyProtection: the word of journal entry <see cref="Entry"/>.</summary>
public sealed record JournalQuestion(byte WordNumber, byte Entry, byte PageNumber, string Answer)
    : CopyProtectionQuestion(WordNumber, PageNumber, Answer);

/// <summary>
/// The question-and-answer loop of both copy protection checks, the same in CoK and DKK, driven one reply at a time: up to three tries.
/// camp.pas:RuleBookCheck (CoK 141-169, DKK 139-165) asks one question each time; copyprot.pas:CopyProtection (CoK 50-106, DKK 33-89)
/// asks a fresh one after each wrong reply. Each game's table picks the question.
/// </summary>
public sealed class CopyProtectionSession<TQuestion>(Func<TQuestion> choose, bool freshQuestionEachTry = false)
    where TQuestion : CopyProtectionQuestion
{
    public const int Attempts = 3;

    private readonly Func<TQuestion> choose = choose ?? throw new ArgumentNullException(nameof(choose));
    private int attempt;

    /// <summary>The question being asked, or null before <see cref="Start"/> and after the check ends.</summary>
    public TQuestion? Question { get; private set; }

    /// <summary>True when the check has ended: passed, three wrong replies, or cancelled.</summary>
    public bool Complete { get; private set; }

    /// <summary>True when a reply was right.</summary>
    public bool Passed { get; private set; }

    public int AttemptsRemaining => Complete ? 0 : Attempts + 1 - attempt;

    public void Start()
    {
        if (Question is not null)
        {
            throw new InvalidOperationException("The copy protection prompt is already active.");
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
            throw new InvalidOperationException("No copy protection prompt is active.");
        }

        Passed = ReadStringReply.UpCase(reply) == Question.Answer;
        if (Passed || attempt == Attempts)
        {
            Complete = true;
            Question = null;
            return;
        }

        attempt++;
        if (freshQuestionEachTry)
        {
            Question = choose();
        }
    }

    public void Cancel()
    {
        Question = null;
        Complete = true;
        Passed = false;
        attempt = 0;
    }
}
