using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// OVL16.PAS:1510-1551, ChooseHeadAndBody (PoR), the one step a game may add to the creation.
public sealed class CharacterCreationScreenTests
{
    private sealed class Host : ICharacterCreationHost, IPortraitChooser, IIconEditorArt
    {
        public int Heads { get; private set; }

        public int Bodies { get; private set; }

        public bool IconWindow { get; private set; }

        public CreationList? List(int step) => null;

        public void Choose(int step, int index)
        {
        }

        public void DrawListWindow(IndexedCanvas canvas)
        {
        }

        public void Roll()
        {
        }

        public void DrawSheet(IndexedCanvas canvas)
        {
        }

        public bool Rename(string name) => true;

        public string Name => "AB";

        public IPortraitChooser Portraits => this;

        public void Draw(IndexedCanvas canvas)
        {
        }

        public void NextHead() => Heads++;

        public void NextBody() => Bodies++;

        public IIconEditorArt IconArt => this;

        public void DrawIconWindow(IndexedCanvas canvas) => IconWindow = true;

        public IconLook DefaultIcon() => new(0, 0, 1, [0, 0, 0, 0, 0, 0]);

        public void SetIcon(IconLook look)
        {
        }

        /// <summary>How many writes fail before one succeeds.</summary>
        public int Failures { get; set; }

        public int Saves { get; private set; }

        public string? SaveFailure { get; private set; }

        public string? Save(bool overwrite)
        {
            Saves++;
            SaveFailure = Saves <= Failures ? "no room" : null;
            return null;
        }

        public byte MaximumHead => 1;

        public byte MaximumBody => 1;

        public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors) => null;

        public IconImage? LoadBacking() => null;
    }

    // saveload.pas:SaveChar (DKK 329-336): a character that cannot be written is offered again, and No gives it up.
    [Theory]
    [InlineData("YY", 2, false)]
    [InlineData("YN", 1, false)]
    [InlineData("Y", 1, true)]
    public void AFailedSaveIsOfferedAgain(string answers, int saves, bool open)
    {
        var host = new Host { Failures = 1 };
        var canvas = new IndexedCanvas(320, 200);
        var screen = new CharacterCreationScreen(
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), InterfaceState.MainMenu, host);
        screen.Open(canvas);

        // Keep the roll, name the character, keep the head and body, leave the icon editor and accept the icon.
        foreach (var key in "NAB\rKEY" + answers)
        {
            screen.PressKey(canvas, key, extendedKey: false);
        }

        Assert.Equal((saves, open), (host.Saves, screen.IsOpen));
    }

    [Fact]
    public void HeadAndBodyStepUntilKeep()
    {
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screen = new CharacterCreationScreen(
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), InterfaceState.MainMenu, host);
        screen.Open(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                screen.PressKey(canvas, key, extendedKey: false);
            }
        }

        // Keep the roll, name the character, then Head twice, Body and Escape, which does not leave.
        Type("NAB\rHHB\u001b");
        Assert.Equal((2, 1, false), (host.Heads, host.Bodies, host.IconWindow));
        Type("K");

        Assert.True(host.IconWindow);
    }
}
