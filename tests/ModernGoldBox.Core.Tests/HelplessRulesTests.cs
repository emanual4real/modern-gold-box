using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace ModernGoldBox.Core.Tests;

public sealed class HelplessRulesTests
{
    // CoK gdconsts.pas:561 lists 31 and 51 to 53. DKK's list (1550) leaves out 51; the user counts it in both (CH-11, 2026-12-24).
    [Fact]
    public void FourEffectsMakeACreatureHelpless() =>
        Assert.Equal(
            [31, 51, 52, 53],
            Enumerable.Range(0, 256).Where(id => HelplessRules.IsHelplessEffect((EffectKind)id)));
}
