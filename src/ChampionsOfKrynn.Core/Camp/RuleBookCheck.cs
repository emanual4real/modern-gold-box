using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class RuleBookCheck : ICampCopyProtectionChallenge
{
    private readonly DocumentationCopyProtectionChallenge challenge;

    public RuleBookCheck(
        IRandom random,
        Func<CopyProtectionQuestion, string?> answerReader)
    {
        challenge = new(
            random,
            answerReader);
    }

    public IReadOnlyList<byte> ProtectionMark =>
        challenge.ProtectionMark;

    public bool Verify() =>
        challenge.Verify();
}
