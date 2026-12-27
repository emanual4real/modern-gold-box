namespace ModernGoldBox.Presentation.Tests;

// User decisions 2026-12-23 and 2026-12-27: only Enter, a word's letter, a click or the timeout answers the Play / Demo menu.
public sealed class TitleChoiceMenuTests
{
    [Theory]
    [InlineData((char)27, false, true)]
    [InlineData((char)27, true, true)]
    [InlineData((char)72, true, true)]
    [InlineData((char)80, true, true)]
    [InlineData((char)75, true, false)]
    [InlineData((char)77, true, false)]
    [InlineData((char)13, false, false)]
    [InlineData('P', false, false)]
    [InlineData('4', false, false)]
    public void EscapeAndOtherExtendedKeysAreIgnored(char key, bool extended, bool ignored) =>
        Assert.Equal(ignored, TitleChoiceMenu.Ignores(key, extended));
}
