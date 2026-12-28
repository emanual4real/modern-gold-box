using ModernGoldBox.Core.Scripting;

namespace ModernGoldBox.Core.Tests;

public sealed class ScriptPartyRulesTests
{
    // CoK eclvm.pas:EclCheckParty and PoR OVL03.PAS:ScanPartyCommand: the average is truncated.
    [Fact]
    public void APartyValueHasALowestHighestAndAverage()
    {
        Assert.Equal((3, 12, 6), ScriptPartyRules.Spread([12, 3, 4]));
        Assert.Equal((255, 0, 0), ScriptPartyRules.Spread([]));
    }

    // CoK eclvm.pas:EclPartyStrength: (4 x 3 + 20 + 5 x 4 + 5 x 2 + 8 x 1) / 10; low armor and to-hit add nothing.
    [Fact]
    public void AMemberAddsToThePartysStrength()
    {
        Assert.Equal(7, ScriptPartyRules.Strength(3, 1, 20, 64, 41));
        Assert.Equal(2, ScriptPartyRules.Strength(0, 0, 20, 50, 30));
    }

    // OVL03.PAS:RollSurpriseCommand: the numbers needed are 4 + 2 - 1 = 5 and 3 + 2 - 2 = 3.
    [Theory]
    [InlineData(5, 4, 1)]
    [InlineData(6, 3, 2)]
    [InlineData(5, 3, 2)]
    [InlineData(6, 4, 0)]
    public void TwoDiceSayWhoIsSurprised(int one, int two, byte result)
    {
        var rolls = new Queue<int>([one, two]);

        Assert.Equal(result, ScriptPartyRules.Surprise(1, 3, 2, 4, rolls.Dequeue));
    }
}
