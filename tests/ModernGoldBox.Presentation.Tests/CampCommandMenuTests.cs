using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK camp.pas:CampMainMenu (1295-1357): Save View Magic Rest Alter Fix Exit; extended keys select a member; Escape is Exit.
public sealed class CampCommandMenuTests
{
    private sealed class State : ICampPartyState
    {
        public List<byte> Selected { get; } = [];
        public IReadOnlyList<IPartyMember> Party => [];
        public int CurrentIndex => -1;
        public InterfaceState Interface => InterfaceState.Camping;
        public void SelectAdjacent(byte key) => Selected.Add(key);
        public void RemoveCurrent() { }
        public void SelectMember(int index) { }

        public void MoveCurrent(bool up) { }
        public byte Difficulty { get; set; } = 1;
        public byte TextDelay { get; set; }
    }

    private static (CampCommandMenu Menu, State State, IndexedCanvas Canvas, HorizontalMenuView View) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var view = new HorizontalMenuView(text, new HorizontalMenu());
        var state = new State();
        var canvas = new IndexedCanvas(320, 200);
        var menu = new CampCommandMenu(view, new PartyRosterPanel(text), state);
        menu.Open(canvas);
        return (menu, state, canvas, view);
    }

    [Theory]
    [InlineData('S', CampCommandChoice.Save)]
    [InlineData('V', CampCommandChoice.View)]
    [InlineData('M', CampCommandChoice.Magic)]
    [InlineData('R', CampCommandChoice.Rest)]
    [InlineData('A', CampCommandChoice.Alter)]
    [InlineData('F', CampCommandChoice.Fix)]
    [InlineData('E', CampCommandChoice.Exit)]
    public void AnInitialChoosesItsWord(char key, CampCommandChoice expected)
    {
        var (menu, _, canvas, view) = Open();

        var answer = view.PressKey(canvas, key, false)!.Value;

        Assert.Equal(expected, menu.Answer(canvas, answer, view.Menu.ExtendedKey));
    }

    [Fact]
    public void EscapeIsExit()
    {
        var (menu, _, canvas, view) = Open();

        var answer = view.PressKey(canvas, (char)27, false)!.Value;

        Assert.Equal(CampCommandChoice.Exit, menu.Answer(canvas, answer, view.Menu.ExtendedKey));
    }

    [Fact]
    public void AnArrowSelectsAnotherMemberAndTheMenuStaysUp()
    {
        var (menu, state, canvas, view) = Open();

        var answer = view.PressKey(canvas, (char)80, true)!.Value;

        Assert.Null(menu.Answer(canvas, answer, view.Menu.ExtendedKey));
        Assert.Equal([(byte)80], state.Selected);
        Assert.True(view.IsOpen);
    }

    // camp.pas:1311-1328 (savedChoice): the menu comes back on the word last chosen; entering camp starts on Save.
    [Fact]
    public void TheMenuReopensOnTheWordLastChosenAndBeginStartsOnSave()
    {
        var (menu, _, canvas, view) = Open();
        var answer = view.PressKey(canvas, 'A', false)!.Value;
        menu.Answer(canvas, answer, view.Menu.ExtendedKey);

        menu.Open(canvas);
        Assert.Equal(5, view.Menu.SelectedChoice);

        menu.Begin(canvas);
        Assert.Equal(1, view.Menu.SelectedChoice);
    }
}
