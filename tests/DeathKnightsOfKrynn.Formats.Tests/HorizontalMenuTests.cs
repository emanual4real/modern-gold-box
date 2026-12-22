using DeathKnightsOfKrynn.Core.Input;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from menucore.pas (DKK) MenuHorizontal 40-, NormalizeMenu 446, BuildSpans 161, MoveLeft 408, MoveRight 419,
// MoveVertical 430 and MapMenuKey 485.
public sealed class HorizontalMenuTests
{
    private static HorizontalMenu Make(string menu, byte maximum = 19)
    {
        var m = new HorizontalMenu();
        m.EnableChoices(maximum);
        m.Begin(menu);
        return m;
    }

    [Fact]
    public void SpansFollowTheCapitals()
    {
        var m = Make("Yes No Maybe");
        Assert.Equal(3, m.WordCount);
        Assert.Equal("Yes No Maybe", m.WorkMenu);
        Assert.Equal([1, 5, 8], new[] { m.FirstCharacter(1), m.FirstCharacter(2), m.FirstCharacter(3) });
        Assert.Equal(1, m.SelectedChoice);
    }

    [Fact]
    public void OnlyEnabledWordsAreOffered()
    {
        var m = new HorizontalMenu();
        byte count = 0;
        m.AppendChoice(0, ref count);
        m.AppendChoice(2, ref count);
        m.Begin("Aim Bash Cast ");
        Assert.Equal("Aim Cast", m.WorkMenu);
        Assert.Equal(2, m.WordCount);
        Assert.Equal(2, m.MapMenuKey('C'));
        Assert.Equal(255, m.MapMenuKey('B'));
    }

    [Fact]
    public void HotkeyAnswersWithItsOrdinalAndSelectsTheWord()
    {
        var m = Make("Yes No Maybe");
        Assert.Equal((byte?)2, m.PressKey('m', false, false));
        Assert.Equal(3, m.SelectedChoice);
        Assert.False(m.ExtendedKey);
    }

    [Fact]
    public void EnterAnswersWithTheHighlightedWord()
    {
        var m = Make("Yes No Maybe");
        Assert.Null(m.PressKey((char)77, true, false));
        Assert.Equal(2, m.SelectedChoice);
        Assert.Equal((byte?)1, m.PressKey((char)13, false, false));
    }

    [Fact]
    public void ArrowsWrapAround()
    {
        var m = Make("Yes No Maybe");
        Assert.Null(m.PressKey((char)75, true, false));
        Assert.Equal(3, m.SelectedChoice);
        Assert.Null(m.PressKey((char)77, true, false));
        Assert.Equal(1, m.SelectedChoice);
    }

    [Fact]
    public void EscapeAnswersWithItsOwnCode()
    {
        var m = Make("Yes No");
        Assert.Equal((byte?)27, m.PressKey((char)27, false, false));
        Assert.True(m.ExtendedKey);
    }

    [Fact]
    public void KeypadDigitsMoveWhenNoWordHasThem()
    {
        var m = Make("Yes No Maybe");
        Assert.Null(m.PressKey('6', false, false));
        Assert.Equal(2, m.SelectedChoice);
        Assert.Null(m.PressKey('4', false, false));
        Assert.Equal(1, m.SelectedChoice);
    }

    [Fact]
    public void TwoRowMenuMovesBetweenRowsAndClamps()
    {
        var m = Make("Aim Bash Cast@Drop Exit");
        Assert.True(m.TwoRows);
        m.SelectedChoice = 3;
        Assert.Null(m.PressKey((char)80, true, false));
        Assert.Equal(5, m.SelectedChoice); // 3 + 3 = 6 is past the last word, so it clamps to 5
        Assert.Null(m.PressKey((char)72, true, false));
        Assert.Equal(2, m.SelectedChoice); // 5 - 3
    }

    [Fact]
    public void AllowExitTurnsDigitsIntoArrowCodes()
    {
        var m = Make("Yes No");
        Assert.Equal((byte?)80, m.PressKey('2', false, true));
        Assert.True(m.ExtendedKey);
        Assert.Equal((byte?)(byte)'7', m.PressKey('\\', false, true));
    }
}
