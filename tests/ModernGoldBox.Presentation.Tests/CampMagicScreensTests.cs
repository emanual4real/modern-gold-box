using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// DKK camp.pas:CampMagicMenu (671-697): Cast Memorize Scribe Display Rest Exit, each screen coming back to the menu.
public sealed class CampMagicScreensTests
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
        public IReadOnlyList<IPartyMember> Party { get; } = [new Member("Tas"), new Member("Flint")];
        public int CurrentIndex { get; private set; }
        public InterfaceState Interface => InterfaceState.Camping;
        public byte Difficulty { get; set; } = 1;
        public byte TextDelay { get; set; }
        public void SelectAdjacent(byte key) => CurrentIndex = 1 - CurrentIndex;
        public void SelectMember(int index) => CurrentIndex = index;
        public void MoveCurrent(bool up) { }
        public void RemoveCurrent() { }
    }

    // A party with nobody to act on: Cast, Memorize and Scribe do nothing, so no screen of theirs is needed.
    private sealed class Host : ICampMagicHost
    {
        public int Frames { get; private set; }
        public bool HasMember => false;
        public CastScreen CastScreen => throw new NotSupportedException();
        public ISpellPreparationHost NewPreparation() => throw new NotSupportedException();
        public void DrawDisplayFrame(IndexedCanvas canvas) => Frames++;
        public IReadOnlyList<(string Text, bool Heading)> EffectRows => [("Tas", true)];
    }

    private static (CampMagicScreens Screens, State State, Host Host, IndexedCanvas Canvas) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var state = new State();
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screens = new CampMagicScreens(
            text, new HorizontalMenuView(text, new HorizontalMenu()), new PartyRosterPanel(text), state, host);
        screens.Begin(canvas);
        return (screens, state, host, canvas);
    }

    [Theory]
    [InlineData('R', CampMagicResult.Rest)]
    [InlineData('E', CampMagicResult.Exit)]
    [InlineData('C', CampMagicResult.Stay)]
    [InlineData('M', CampMagicResult.Stay)]
    [InlineData('S', CampMagicResult.Stay)]
    public void AWordGoesWhereItShould(char key, CampMagicResult expected)
    {
        var (screens, _, _, canvas) = Open();

        Assert.Equal(expected, screens.PressKey(canvas, key, false));
        Assert.True(screens.OnMenu);
    }

    [Fact]
    public void DisplayAsksForTheInterfaceWhenItEndsAndReturnsToTheMenu()
    {
        var (screens, _, host, canvas) = Open();

        screens.PressKey(canvas, 'D', false);
        Assert.Equal(1, host.Frames);
        Assert.False(screens.OnMenu);
        screens.PressKey(canvas, (char)27, false);
        Assert.True(screens.RedrawRequested);
        screens.InterfaceRedrawn(canvas);

        Assert.True(screens.OnMenu);
        Assert.False(screens.RedrawRequested);
    }

    // menucore.pas:HandlePartyClick: the party list's rows start at 4, in columns 17 to 38.
    [Fact]
    public void AClickOnThePartyListPicksThatMember()
    {
        var (screens, state, _, canvas) = Open();

        screens.PressClick(canvas, 20, 5, new MenuClickContext { Interface = InterfaceState.Camping });

        Assert.Equal(1, state.CurrentIndex);
        Assert.True(screens.OnMenu);
    }
}
