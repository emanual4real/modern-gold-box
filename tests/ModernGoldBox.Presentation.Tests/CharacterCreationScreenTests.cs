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

        public string? Save(bool overwrite) => null;

        public byte MaximumHead => 1;

        public byte MaximumBody => 1;

        public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors) => null;

        public IconImage? LoadBacking() => null;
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
