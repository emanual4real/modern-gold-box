using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK camp.pas:CampMainMenu (1295-1357): Save View Magic Rest Alter Fix Exit.
public sealed class CampScreensTests
{
    private sealed class Member(string name) : IPartyMember
    {
        public string Name { get; } = name;
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int CurrentHitPoints => 12;
        public int MaximumHitPoints => 12;
        public int ArmorClass => 5;
    }

    private sealed class State : ICampPartyState
    {
        public List<Member> Members { get; } = [new("Tas"), new("Flint")];
        public IReadOnlyList<IPartyMember> Party => Members;
        public int CurrentIndex { get; private set; }
        public InterfaceState Interface => InterfaceState.Camping;
        public byte Difficulty { get; set; } = 1;
        public byte TextDelay { get; set; }
        public void SelectAdjacent(byte key) => CurrentIndex = 1 - CurrentIndex;
        public void SelectMember(int index) => CurrentIndex = index;
        public void MoveCurrent(bool up) { }
        public void RemoveCurrent() => Members.RemoveAt(CurrentIndex);
    }

    // Fix has nothing to do, so no rest runs.
    private sealed class Rest : IRestScreenHost
    {
        public int Fixes { get; private set; }
        public ICampRestTime Time => throw new NotSupportedException();
        public byte TextDelay => 0;
        public bool Remaining => false;
        public void BeginPreparationRest() => throw new NotSupportedException();
        public bool BeginFix() { Fixes++; return false; }
        public void BeginFixRest() { }
        public IReadOnlyList<RestNotice> Step(out bool interrupted) { interrupted = false; return []; }
        public IReadOnlyList<RestNotice> FinishHealingRest() => [];
        public IReadOnlyList<RestNotice> FinishCureRest() => [];
        public void End(bool fix, bool interrupted) { }
        public void DrawParty(IndexedCanvas canvas) { }
        public void DrawPositionAndTime(IndexedCanvas canvas) { }
        public void PlaySound(ushort command) { }
    }

    private sealed class Host : ICampScreensHost
    {
        public Rest Resting { get; } = new();
        public int Prepared { get; private set; }
        public IRestScreenHost RestHost => Resting;
        public void PrepareRest() => Prepared++;
        public bool HasMember => false;
        public CastScreen CastScreen => throw new NotSupportedException();
        public ISpellPreparationHost NewPreparation() => throw new NotSupportedException();
        public void DrawDisplayFrame(IndexedCanvas canvas) { }
        public IReadOnlyList<(string Text, bool Heading)> EffectRows => [];
    }

    private static (CampScreens Screens, State State, Host Host, IndexedCanvas Canvas) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var state = new State();
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screens = new CampScreens(
            text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyRosterPanel(text), state, host);
        screens.Begin(canvas);
        return (screens, state, host, canvas);
    }

    [Theory]
    [InlineData('S', CampScreenResult.Save)]
    [InlineData('V', CampScreenResult.View)]
    [InlineData('E', CampScreenResult.Exit)]
    public void AGameWordIsLeftToTheGame(char key, CampScreenResult expected)
    {
        var (screens, _, _, canvas) = Open();

        Assert.Equal(expected, screens.PressKey(canvas, key, false));
    }

    [Fact]
    public void AlterLeavesIconToTheGameAndExitReturnsToTheCampMenu()
    {
        var (screens, _, _, canvas) = Open();

        screens.PressKey(canvas, 'A', false);
        Assert.Equal(CampScreenResult.Icon, screens.PressKey(canvas, 'I', false));
        screens.OpenAlter(canvas);
        screens.PressKey(canvas, 'E', false);

        Assert.Equal(CampScreenResult.Save, screens.PressKey(canvas, 'S', false));
    }

    [Fact]
    public void FixWithNothingToDoStaysOnTheCampMenu()
    {
        var (screens, _, host, canvas) = Open();

        Assert.Equal(CampScreenResult.Stay, screens.PressKey(canvas, 'F', false));
        Assert.Equal(1, host.Prepared);
        Assert.Equal(1, host.Resting.Fixes);
        Assert.False(screens.RedrawRequested);
        Assert.Equal(CampScreenResult.Exit, screens.PressKey(canvas, 'E', false));
    }

    // DKK camp.pas:890 and 1319 pass the redraw flag to MenuHorizontal; the quit question (menucore.pas:1002) does not.
    [Fact]
    public void TheCampMenusAnimateThePictureAndTheQuitQuestionDoesNot()
    {
        var (screens, _, _, canvas) = Open();
        Assert.True(screens.AnimatesPicture);

        screens.PressKey(canvas, 'A', false);
        Assert.True(screens.AnimatesPicture);

        screens.OpenQuit(canvas);
        Assert.False(screens.AnimatesPicture);
    }

    // camp.pas:1309-1311 (DKK): the message window is cleared and the heading written on entry.
    [Fact]
    public void EnteringCampWritesTheHeading()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        Array.Fill(font, (byte)255);
        var text = new CanvasText(font);
        var canvas = new IndexedCanvas(320, 200);
        var screens = new CampScreens(
            text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyRosterPanel(text), new State(), new Host());

        screens.Begin(canvas);

        Assert.Equal(10, canvas[CanvasText.CellSize, 18 * CanvasText.CellSize]);
    }

    [Fact]
    public void AClickOnThePartyListPicksThatMemberOnAlter()
    {
        var (screens, state, _, canvas) = Open();
        screens.PressKey(canvas, 'A', false);

        screens.PressClick(canvas, 20, 5, new MenuClickContext { Interface = InterfaceState.Camping });

        Assert.Equal(1, state.CurrentIndex);
    }

    // camp.pas:1169 (CoK), camp.pas:1338 (DKK), OVL15.PAS:885 (PoR): "Quit to DOS" follows SaveGame, saved or not.
    [Fact]
    public void ASlotLetterIsGivenToTheGame()
    {
        var (screens, _, _, canvas) = Open();
        screens.OpenSaveSlots(canvas);

        Assert.Equal(CampScreenResult.SaveSlot, screens.PressKey(canvas, 'C', false));
        Assert.Equal('C', screens.SaveSlot);
    }

    [Theory]
    [InlineData('Y', CampScreenResult.Quit)]
    [InlineData('N', CampScreenResult.Stay)]
    public void EscapeAtTheSlotsStillAsksToQuit(char answer, CampScreenResult expected)
    {
        var (screens, _, _, canvas) = Open();
        screens.OpenSaveSlots(canvas);

        screens.PressKey(canvas, (char)27, true);

        Assert.Equal(CampShown.Quit, screens.Shown);
        Assert.Equal(expected, screens.PressKey(canvas, answer, false));
    }

    // menucore.pas:742-752: Escape asks again, and No is highlighted.
    [Fact]
    public void TheQuitQuestionAsksAgainOnEscapeAndDefaultsToNo()
    {
        var (screens, _, _, canvas) = Open();
        screens.OpenQuit(canvas);

        screens.PressKey(canvas, (char)27, true);
        Assert.Equal(CampShown.Quit, screens.Shown);
        Assert.Equal(CampScreenResult.Stay, screens.PressKey(canvas, '\r', false));

        Assert.Equal(CampScreenResult.Exit, screens.PressKey(canvas, 'E', false));
    }

    // menucore.pas:HandlePartyClick: the party list's rows start at 4.
    [Fact]
    public void AClickOnThePartyListPicksThatMember()
    {
        var (screens, state, _, canvas) = Open();

        screens.PressClick(canvas, 20, 5, new MenuClickContext { Interface = InterfaceState.Camping });

        Assert.Equal(1, state.CurrentIndex);
    }
}
