using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// camp.pas:98-170 RuleBookCheck, with the reply read through
/// <paramref name="replyReader"/>. Unlike copyprot.pas CopyProtection, it
/// does not touch the protMark watermark.
/// </summary>
public sealed class RuleBookCheck(
    IRandom random,
    Func<RuleBookQuestion, string?> replyReader) : ICampCopyProtectionChallenge
{
    private readonly IRandom random =
        random ?? throw new ArgumentNullException(nameof(random));
    private readonly Func<RuleBookQuestion, string?> replyReader =
        replyReader ?? throw new ArgumentNullException(nameof(replyReader));

    public bool Verify()
    {
        var prompt = new RuleBookSession(() => RuleBookTable.Choose(random));
        prompt.Start();
        while (prompt.Question is { } question)
        {
            prompt.Submit(replyReader(question));
        }

        return prompt.Passed;
    }
}
