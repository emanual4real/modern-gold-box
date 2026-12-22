using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CampMenuTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private sealed class State : ICampState
    {
        public IReadOnlyList<DeathKnightsCharacter> Party { get; } = [];

        public int CurrentIndex => -1;

        public List<byte> Selected { get; } = [];

        public void SelectAdjacent(byte key) => Selected.Add(key);

        public void MoveCurrent(bool up)
        {
        }

        public byte Difficulty { get; set; } = 2;

        public byte TextDelay { get; set; } = 4;
    }

    private static (CampMenu Menu, IndexedCanvas Canvas) Open() => Open(new State());

    private static (CampMenu Menu, IndexedCanvas Canvas) Open(State state)
    {
        var text = Text();
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyPanel(text), state);
        var canvas = new IndexedCanvas(320, 200);
        menu.Begin(canvas);
        return (menu, canvas);
    }

    // camp.pas:1306-1321: the heading is written in light green at (1,18).
    [Fact]
    public void BeginWritesTheHeading()
    {
        var (menu, canvas) = Open();
        Assert.True(menu.IsOpen);
        Assert.Equal(10, canvas[1 * 8, 18 * 8]);
    }

    // camp.pas:1327-1347: the first word is Save; Enter chooses it.
    [Fact]
    public void EnterChoosesSave()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Save, menu.PressKey(canvas, '\r', false)?.Choice);
    }

    [Fact]
    public void EscapeIsExit()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, (char)27, true)?.Choice);
    }

    // camp.pas:1342: after a save, the quit question defaults to no.
    [Fact]
    public void TheQuitQuestionDefaultsToNo()
    {
        var (menu, canvas) = Open();
        menu.AskQuit(canvas);
        Assert.Equal(CampChoice.QuitNo, menu.PressKey(canvas, '\r', false)?.Choice);
    }

    // camp.pas:843-875: Slower steps the game delay up; Exit goes back to the Alter menu.
    [Fact]
    public void TheSpeedMenuStepsTheDelay()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false); // Alter
        menu.PressKey(canvas, 'S', false); // Speed
        menu.PressKey(canvas, 'S', false); // Slower
        Assert.Equal(5, state.TextDelay);
        menu.PressKey(canvas, 'F', false); // Faster
        menu.PressKey(canvas, 'F', false);
        Assert.Equal(3, state.TextDelay);
        menu.PressKey(canvas, 'E', false); // Exit the speed menu, back in Alter
        Assert.Null(menu.PressKey(canvas, 'E', false)); // Exit Alter, back in the camp menu
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, 'E', false)?.Choice);
    }

    // camp.pas:823-841: the level picked is stored as 1..5.
    [Fact]
    public void TheLevelMenuStoresTheLevel()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'L', false);
        menu.PressKey(canvas, 'C', false); // Champion
        Assert.Equal(5, state.Difficulty);
    }

    // camp.pas:757-798: in the order menu an arrow key selects the adjacent member while nothing is selected.
    [Fact]
    public void TheOrderMenuSelectsAdjacentMembers()
    {
        var state = new State();
        var (menu, canvas) = Open(state);
        menu.PressKey(canvas, 'A', false);
        menu.PressKey(canvas, 'O', false);
        menu.PressKey(canvas, (char)80, true);
        Assert.Equal([(byte)80], state.Selected);
    }
}
