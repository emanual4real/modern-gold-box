using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

public sealed class ItemToggleRulesTests
{
    [Theory]
    [InlineData(0x80, true, ItemToggleAction.ItemEffect)]
    [InlineData(0x82, false, ItemToggleAction.ItemEffect)]
    [InlineData(0x83, true, ItemToggleAction.RecalculateStrength)]
    [InlineData(0x89, false, ItemToggleAction.EndSpiritualHammer)]
    [InlineData(0x89, true, ItemToggleAction.None)]
    [InlineData(0x81, true, ItemToggleAction.None)]
    public void TheSpecialByteChoosesTheAction(byte special, bool equipping, ItemToggleAction expected)
    {
        // viewchar.pas:ToggleItemEffect (CoK 596-609).
        Assert.Equal(expected, ItemToggleRules.ActionFor(special, equipping));
    }
}
