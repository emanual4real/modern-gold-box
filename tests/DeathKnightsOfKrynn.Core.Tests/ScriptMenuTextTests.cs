using DeathKnightsOfKrynn.Core.Input;

namespace DeathKnightsOfKrynn.Core.Tests;

public sealed class ScriptMenuTextTests
{
    // eclmenu.pas:MenuToOptions 744-760.
    [Fact]
    public void TildeMarksTheHotkeyAndIsRemoved()
    {
        var (menu, options, count) = ScriptMenuText.MenuToOptions("~Yes ~No");
        Assert.Equal("Yes No", menu);
        Assert.Equal("YN", options);
        Assert.Equal(2, count);
    }

    [Fact]
    public void CapitalsAreLowerCased()
    {
        var (menu, _, _) = ScriptMenuText.MenuToOptions("~FIGHT");
        Assert.Equal("Fight", menu);
    }

    // SOURCE DEFECT eclmenu.pas:749-751: a digit gets 32 added too.
    [Fact]
    public void DigitsAreShiftedLikeTheSource()
    {
        var (menu, _, _) = ScriptMenuText.MenuToOptions("0");
        Assert.Equal("P", menu);
    }
}
