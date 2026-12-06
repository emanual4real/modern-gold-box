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
        var prompt = new CopyProtectionPromptSession(random);
        prompt.Start();
        while (prompt.Question is { } question)
        {
            protectionMark[1] = 1;
            protectionMark[2] = 1;
            var answer = answerReader(question);
            prompt.Submit(answer);
        }

        protectionMark[3] = 1;
        protectionMark[4] = 1;
        return prompt.Succeeded;
    }
}
