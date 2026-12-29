using Microsoft.Xna.Framework.Input;
using ModernGoldBox.MonoGame;

namespace ModernGoldBox.Desktop.Tests;

// c_keys.pas: Home 71, Up 72, Page Up 73, Left 75, Right 77, End 79, Down 80, Page Down 81.
public sealed class MenuKeysTests
{
    [Theory]
    [InlineData(Keys.Up, 72, true)]
    [InlineData(Keys.Down, 80, true)]
    [InlineData(Keys.Home, 71, true)]
    [InlineData(Keys.End, 79, true)]
    [InlineData(Keys.PageUp, 73, true)]
    [InlineData(Keys.PageDown, 81, true)]
    [InlineData(Keys.Enter, 13, false)]
    [InlineData(Keys.Q, 'Q', false)]
    [InlineData(Keys.NumPad7, '7', false)]
    public void AKeyIsReadAsTheOriginalReadsIt(Keys key, int character, bool extended) =>
        Assert.Equal(((char)character, extended), MenuKeys.Of(key));

    [Fact]
    public void AKeyTheMenusDoNotReadIsNothing() => Assert.Null(MenuKeys.Of(Keys.LeftShift));

    [Fact]
    public void AnArrowComesBeforeALetterHeldWithIt() =>
        Assert.Equal(((char)72, true), MenuKeys.Of(key => key is Keys.A or Keys.Up));

    // CoK combat.pas:346-358: the scan codes of Alt-Q, Alt-A, Alt-X and Alt-M.
    [Theory]
    [InlineData(Keys.Q, 16)]
    [InlineData(Keys.A, 30)]
    [InlineData(Keys.X, 45)]
    [InlineData(Keys.M, 50)]
    public void AltCommandsAreExtendedKeys(Keys key, int code) =>
        Assert.Equal(((char)code, true), MenuKeys.OfAlt(candidate => candidate == key));
}
