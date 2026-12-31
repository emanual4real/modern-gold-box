using Krynn.Presentation;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class ExplorationMenusTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static (ExplorationMenus Menus, IndexedCanvas Canvas, CanvasText Text) Start(bool overland = false)
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu())) { Overland = overland };
        menus.Open(canvas);
        return (menus, canvas, text);
    }

    // explore.pas:114-128: Cast and View are words 3 and 4 of the 3D menu, Encamp 5, Search and Look 6 and 7 (Move is 1).
    [Theory]
    [InlineData('S', ExplorationCommand.ToggleSearch)]
    [InlineData('L', ExplorationCommand.Look)]
    [InlineData('A', ExplorationCommand.Area)]
    [InlineData('E', ExplorationCommand.Encamp)]
    [InlineData('C', ExplorationCommand.Cast)]
    [InlineData('V', ExplorationCommand.View)]
    public void TheWordsThatDoNotMoveGiveTheirCommands(char key, ExplorationCommand expected)
    {
        var (menus, canvas, text) = Start();

        Assert.Equal(expected, menus.PressKey(canvas, key, false, text));
        Assert.False(menus.ExtendedMode);
    }

    // explore.pas:130-134: Up and Down in the main menu pick the member before or after.
    [Theory]
    [InlineData(72)]
    [InlineData(80)]
    public void UpAndDownInTheMainMenuSelectAMember(int key)
    {
        var (menus, canvas, text) = Start();

        Assert.Equal(ExplorationCommand.SelectMember, menus.PressKey(canvas, (char)key, true, text));
        Assert.Equal(key, menus.MemberKey);
        Assert.False(menus.ExtendedMode);
    }

    // explore.pas:152-158: the overland menu offers Move and Encamp only.
    [Theory]
    [InlineData('S')]
    [InlineData('L')]
    [InlineData('C')]
    public void TheOverlandMenuHasOnlyMoveAndEncamp(char key)
    {
        var (menus, canvas, text) = Start(overland: true);

        Assert.Null(menus.PressKey(canvas, key, false, text));
        Assert.False(menus.ExtendedMode);
    }

    // explore.pas:166-189: the arrows, Page keys, Home and End set the eight facings, and the party steps.
    [Theory]
    [InlineData(72, 0)]
    [InlineData(73, 1)]
    [InlineData(77, 2)]
    [InlineData(81, 3)]
    [InlineData(80, 4)]
    [InlineData(79, 5)]
    [InlineData(75, 6)]
    [InlineData(71, 7)]
    public void TheOverlandKeysChooseTheFacing(int key, int facing)
    {
        var (menus, canvas, text) = Start(overland: true);
        menus.PressKey(canvas, 'M', false, text);

        Assert.Equal(ExplorationCommand.StepOverland, menus.PressKey(canvas, (char)key, true, text));
        Assert.Equal(facing, menus.OverlandDirection);
    }

    // User decision of 2026-12-27: Escape leaves the arrow menu without a step (DKK explore.pas:173-183 also steps).
    // DKK menucore.pas:PartyClick (230-238) and HandlePartyClick (242-263): in the 3D view a click on another member makes it current.
    [Fact]
    public void AClickOnThePartyListAsksForThatMember()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var canvas = new IndexedCanvas(320, 200);
        var menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
        menus.Open(canvas);
        menus.SetPartyList(3, 0);

        Assert.Equal(ExplorationCommand.SelectMember, menus.PressClick(canvas, 20, 5, text));
        Assert.Equal(1, menus.ClickedMember);
        // Below the last member there is nothing to click.
        Assert.Null(menus.PressClick(canvas, 20, 7, text));
    }

    [Fact]
    public void EscapeOverlandLeavesTheMenuWithoutAStep()
    {
        var (menus, canvas, text) = Start(overland: true);
        menus.PressKey(canvas, 'M', false, text);
        menus.PressKey(canvas, (char)77, true, text);

        Assert.Null(menus.PressKey(canvas, (char)27, false, text));
        Assert.False(menus.ExtendedMode);
        Assert.Equal(2, menus.OverlandDirection);
    }

    // explore.pas:99-147: Move switches to the arrow keys' menu; the arrows walk and turn; Escape goes back.
    [Fact]
    public void TheMoveWordSwitchesToTheArrowKeysAndEscapeReturns()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
        menus.Open(canvas);

        Assert.Null(menus.PressKey(canvas, 'M', false, text));
        Assert.True(menus.ExtendedMode);
        Assert.Equal(ExplorationCommand.MoveForward, menus.PressKey(canvas, (char)72, true, text));
        Assert.Equal(ExplorationCommand.TurnLeft, menus.PressKey(canvas, (char)75, true, text));
        Assert.Equal(ExplorationCommand.TurnRight, menus.PressKey(canvas, (char)77, true, text));
        Assert.Equal(ExplorationCommand.TurnAround, menus.PressKey(canvas, (char)80, true, text));
        Assert.Null(menus.PressKey(canvas, (char)27, false, text));
        Assert.False(menus.ExtendedMode);
    }
}
