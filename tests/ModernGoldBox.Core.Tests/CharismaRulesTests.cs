using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class CharismaRulesTests
{
    // CoK eclmenu.pas:547-561 and PoR OVL07.PAS:424-437; 2 and 26 are outside both tables.
    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 5)]
    [InlineData(8, 25)]
    [InlineData(12, 25)]
    [InlineData(13, 30)]
    [InlineData(16, 50)]
    [InlineData(18, 60)]
    [InlineData(25, 60)]
    [InlineData(26, 0)]
    public void AScoreHasItsReaction(byte charisma, byte reaction) => Assert.Equal(reaction, CharismaRules.Reaction(charisma));
}
