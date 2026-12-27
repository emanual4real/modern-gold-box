using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK camp.pas:CampAlterMenu (877-911), PartyOrderMenu (757-795), CampSpeedMenu (843-874), CampDifficultyMenu (823-839).
public sealed class CampAlterMenuTests
{
    private sealed class Member(string name) : IPartyMember
    {
        public string Name { get; } = name;
        public bool InPlay { get; set; } = true;
        public bool ReadyToTrain { get; set; }
        public bool IsOpponent { get; set; }
        public int CurrentHitPoints { get; set; } = 12;
        public int MaximumHitPoints { get; set; } = 12;
        public int ArmorClass { get; set; } = 5;
    }

    private sealed class State : ICampPartyState
    {
        public List<Member> Members { get; } = [new("Tas"), new("Flint"), new("Tika")];
        public IReadOnlyList<IPartyMember> Party => Members;
        public int CurrentIndex { get; set; }
        public InterfaceState Interface => InterfaceState.Camping;
        public byte Difficulty { get; set; } = 2;
        public byte TextDelay { get; set; } = 5;

        public void RemoveCurrent()
        {
            Members.RemoveAt(CurrentIndex);
            CurrentIndex = Math.Max(0, CurrentIndex - 1);
        }

        public void SelectAdjacent(byte key) =>
            CurrentIndex = key == 72 ? (CurrentIndex + Members.Count - 1) % Members.Count : (CurrentIndex + 1) % Members.Count;

        public void SelectMember(int index) => CurrentIndex = index;

        public void MoveCurrent(bool up)
        {
            var member = Members[CurrentIndex];
            Members.RemoveAt(CurrentIndex);
            CurrentIndex = up ? (CurrentIndex == 0 ? Members.Count : CurrentIndex - 1) : (CurrentIndex == Members.Count ? 0 : CurrentIndex + 1);
            Members.Insert(CurrentIndex, member);
        }
    }

    private static (CampAlterMenu Menu, State State, IndexedCanvas Canvas, HorizontalMenuView View) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var view = new HorizontalMenuView(text, new HorizontalMenu());
        var state = new State();
        var canvas = new IndexedCanvas(320, 200);
        var menu = new CampAlterMenu(text, view, new PartyRosterPanel(text), state);
        menu.Open(canvas);
        return (menu, state, canvas, view);
    }

    [Theory]
    [InlineData(3, CampAlterOutcome.Icon)]
    [InlineData(1, CampAlterOutcome.Stay)]
    [InlineData(5, CampAlterOutcome.Exit)]
    [InlineData(0, CampAlterOutcome.Stay)]
    public void AlterWordsLeaveOrOpenASubmenu(byte choice, CampAlterOutcome expected)
    {
        var (menu, _, canvas, _) = Open();

        Assert.Equal(expected, menu.Answer(canvas, choice, false));
    }

    [Fact]
    public void EscapeLeavesAndOtherExtendedKeysSelectAnotherMember()
    {
        var (menu, state, canvas, _) = Open();

        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, 80, true));
        Assert.Equal(1, state.CurrentIndex);
        Assert.Equal(CampAlterOutcome.Exit, menu.Answer(canvas, 27, true));
    }

    [Fact]
    public void LevelStoresTheChoicePlusOneAndReturnsToAlter()
    {
        var (menu, state, canvas, _) = Open();
        menu.Answer(canvas, 4, false);

        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, 4, false));

        Assert.Equal(5, state.Difficulty);
        Assert.Equal(CampAlterOutcome.Exit, menu.Answer(canvas, 5, false));
    }

    [Fact]
    public void PlaceMovesTheMemberWithTheArrowsAndSelectGoesBack()
    {
        var (menu, state, canvas, _) = Open();
        menu.Answer(canvas, 0, false);

        menu.Answer(canvas, 0, false); // Select: Place mode
        menu.Answer(canvas, 80, true); // Down moves the member later

        Assert.Equal(["Flint", "Tas", "Tika"], state.Members.Select(m => m.Name));
        Assert.Equal(1, state.CurrentIndex);
        menu.Answer(canvas, 2, false); // Exit, back to Alter
        Assert.Equal(CampAlterOutcome.Exit, menu.Answer(canvas, 5, false));
    }

    // menucore.pas:HandlePartyClick then viewchar.pas:1112-1118: a click is an extended Up that picks the clicked member.
    [Fact]
    public void AClickedMemberBecomesCurrentOnAlterOrderAndLevel()
    {
        var (menu, state, canvas, _) = Open();

        Assert.Equal(CampAlterOutcome.Stay, menu.ClickMember(canvas, 2));
        Assert.Equal(2, state.CurrentIndex);
        menu.Answer(canvas, 0, false); // Order
        menu.ClickMember(canvas, 1);
        Assert.Equal(1, state.CurrentIndex);
        menu.Answer(canvas, 2, false); // Exit
        menu.Answer(canvas, 4, false); // Level
        menu.ClickMember(canvas, 0);

        Assert.Equal(0, state.CurrentIndex);
        Assert.Equal(2, state.Difficulty);
    }

    // camp.pas:779-784 and 865-867: the two submenus that read the extended Up as their own key.
    [Fact]
    public void AClickInPlaceModeOrSpeedActsAsTheUpArrow()
    {
        var (menu, state, canvas, _) = Open();
        menu.Answer(canvas, 0, false);
        menu.ClickMember(canvas, 1);
        menu.Answer(canvas, 0, false); // Select: Place mode

        menu.ClickMember(canvas, 2);

        Assert.Equal(["Flint", "Tas", "Tika"], state.Members.Select(m => m.Name));
        Assert.Equal(0, state.CurrentIndex);
        menu.Answer(canvas, 2, false);
        menu.Answer(canvas, 2, false); // Speed
        var delay = state.TextDelay;
        menu.ClickMember(canvas, 2);

        Assert.Equal(delay + 1, state.TextDelay);
        Assert.Equal(0, state.CurrentIndex);
    }

    [Fact]
    public void SpeedStepsAndExitsBackToAlter()
    {
        var (menu, state, canvas, _) = Open();
        menu.Answer(canvas, 2, false);

        menu.Answer(canvas, 0, false); // Faster
        Assert.Equal(4, state.TextDelay);
        menu.Answer(canvas, 80, true); // Down: faster
        Assert.Equal(3, state.TextDelay);
        menu.Answer(canvas, 2, false); // Exit

        Assert.Equal(CampAlterOutcome.Exit, menu.Answer(canvas, 5, false));
    }

    [Theory]
    [InlineData(5, 0, false, 4, false)]
    [InlineData(5, 1, false, 6, false)]
    [InlineData(5, 2, false, 5, true)]
    [InlineData(5, 72, true, 6, false)]
    [InlineData(9, 72, true, 9, false)]
    [InlineData(0, 80, true, 0, false)]
    [InlineData(5, 27, true, 5, true)]
    public void SpeedSteps(byte delay, int choice, bool extended, byte expectedDelay, bool done)
    {
        Assert.Equal((expectedDelay, done), CampAlterMenu.StepGameSpeed(delay, choice, extended));
    }

    [Theory]
    [InlineData(1, 2, false, 3)]
    [InlineData(4, 5, false, 4)]
    [InlineData(4, 1, true, 4)]
    public void DifficultyIsTheChoicePlusOne(byte current, byte choice, bool extended, byte expected)
    {
        Assert.Equal(expected, CampAlterMenu.NextDifficulty(current, choice, extended));
    }

    // camp.pas:799-819 CampDropMenu (CoK 830-853). Yes is choice 0.
    [Theory]
    [InlineData(true, new[] { "Tas", "Tika" })]
    [InlineData(false, new[] { "Tas", "Flint", "Tika" })]
    public void DropRemovesTheCurrentMemberOnYesAndReturnsToAlterAfterTheMessage(bool yes, string[] left)
    {
        var (menu, state, canvas, view) = Open();
        state.CurrentIndex = 1;
        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, 1, false));
        Assert.Equal(1, view.Menu.SelectedChoice - 1); // the question starts on No
        Assert.Equal(3, state.Members.Count);

        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, (byte)(yes ? 0 : 1), false));
        Assert.Equal(left, state.Members.Select(m => m.Name));

        // Keys wait out the message, then the Alter words work again.
        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, 5, false));
        menu.Advance(canvas, state.TextDelay * 100);
        Assert.Equal(CampAlterOutcome.Exit, menu.Answer(canvas, 5, false));
    }

    [Fact]
    public void DroppingTheOnlyMemberAsksToQuit()
    {
        var (menu, state, canvas, _) = Open();
        state.Members.RemoveRange(1, 2);

        menu.Answer(canvas, 1, false);
        Assert.Equal(CampAlterOutcome.Stay, menu.Answer(canvas, 1, false)); // No
        Assert.Single(state.Members);

        menu.Answer(canvas, 1, false);
        Assert.Equal(CampAlterOutcome.Quit, menu.Answer(canvas, 0, false));
        Assert.Empty(state.Members);
    }
}
