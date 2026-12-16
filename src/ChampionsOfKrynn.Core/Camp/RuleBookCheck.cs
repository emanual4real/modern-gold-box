using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

// PORT DEFECT: camp.pas:98-170 RuleBookCheck asks for a word after a
// rule-book heading. This asks the copyprot.pas:65-106 journal questions.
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
