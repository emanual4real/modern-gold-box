using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CopyProtectionPromptSession
{
    private readonly IRandom random;
    private int attempt;

    public CopyProtectionPromptSession(IRandom random)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
    }

    public CopyProtectionQuestion? Question { get; private set; }

    public bool Complete { get; private set; }

    public bool Succeeded { get; private set; }

    public int AttemptsRemaining =>
        Complete ? 0 : 4 - attempt;

    public void Start()
    {
        if (Question is not null)
        {
            throw new InvalidOperationException(
                "The copy-protection prompt is already active.");
        }

        Complete = false;
        Succeeded = false;
        attempt = 1;
        Question = NextQuestion();
    }

    public void Submit(string? answer)
    {
        if (Complete || Question is null)
        {
            throw new InvalidOperationException(
                "No copy-protection prompt is active.");
        }

        // copyprot.pas:99 reads the reply with TextRend.readString, which
        // upper-cases it (textrend.pas:444-445).
        if (ReadStringReply.UpCase(answer) == Question.Answer)
        {
            Succeeded = true;
            Complete = true;
            Question = null;
            return;
        }

        if (attempt == 3)
        {
            Complete = true;
            Question = null;
            return;
        }

        attempt++;
        Question = NextQuestion();
    }

    public void Cancel()
    {
        Question = null;
        Complete = true;
        Succeeded = false;
        attempt = 0;
    }

    private CopyProtectionQuestion NextQuestion()
    {
        // copyprot.pas:72-76: Random(1) is always zero. Random(25)+1
        // therefore asks only journal entries 1..25 in this release.
        var sourceGroup = random.Next(0, 0);
        var codeIndex = sourceGroup == 0
            ? random.Next(1, 25)
            : random.Next(26, 50);
        if (sourceGroup != 0 || codeIndex is < 1 or > 25)
        {
            throw new InvalidOperationException(
                "The source-defect group selected a tavern question.");
        }

        return CopyProtectionTable.GetQuestion(codeIndex);
    }
}
