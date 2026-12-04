using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class DocumentationCopyProtectionChallenge :
    ICampCopyProtectionChallenge
{
    private readonly IRandom random;
    private readonly Func<CopyProtectionQuestion, string?> answerReader;
    private readonly byte[] protectionMark = new byte[5];

    public DocumentationCopyProtectionChallenge(
        IRandom random,
        Func<CopyProtectionQuestion, string?> answerReader)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.answerReader = answerReader ??
            throw new ArgumentNullException(nameof(answerReader));
    }

    public IReadOnlyList<byte> ProtectionMark =>
        protectionMark;

    public bool Verify()
    {
        Array.Clear(protectionMark);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            // copyprot.pas:72-76: Random(1) is always zero. Random(25)+1
            // therefore asks only journal entries 1..25 in this release.
            var sourceGroup = random.Next(0, 0);
            protectionMark[1] = 1;
            var codeIndex = sourceGroup == 0
                ? random.Next(1, 25)
                : random.Next(26, 50);
            if (sourceGroup != 0 || codeIndex is < 1 or > 25)
            {
                throw new InvalidOperationException(
                    "The source-defect group selected a tavern question.");
            }

            protectionMark[2] = 1;
            var question = CopyProtectionTable.GetQuestion(codeIndex);
            var answer = answerReader(question);
            if (answer is not null &&
                answer.Equals(
                    question.Answer,
                    StringComparison.Ordinal))
            {
                protectionMark[3] = 1;
                protectionMark[4] = 1;
                return true;
            }
        }

        protectionMark[3] = 1;
        protectionMark[4] = 1;
        return false;
    }
}
