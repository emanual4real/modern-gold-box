using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

public sealed class CharacterModifyScreenTests
{
    private sealed class Host : ICharacterModifyHost
    {
        public bool Kept { get; private set; }

        public bool CanModify => true;

        public string Name { get; private set; } = "A";

        public void SetName(string name) => Name = name;

        public void DrawSheet(IndexedCanvas canvas)
        {
        }

        public void PrintStat(IndexedCanvas canvas, int stat, bool active)
        {
        }

        public void PrintHitPoints(IndexedCanvas canvas, bool active)
        {
        }

        public void PrintCombatStats(IndexedCanvas canvas)
        {
        }

        public void Adjust(int field, bool increase)
        {
        }

        public void Restore()
        {
        }

        public void Keep() => Kept = true;

        public double MessageMilliseconds => 0;
    }

    // The user's decision of 2026-12-28: a blank name is not kept.
    [Fact]
    public void ABlankNameIsNotKept()
    {
        var host = new Host();
        var canvas = new IndexedCanvas(320, 200);
        var screen = new CharacterModifyScreen(
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), InterfaceState.MainMenu, host);
        screen.Open(canvas);
        void Press(char key, bool extended = false) => screen.PressKey(canvas, key, extended);

        // Up twice from strength is the name; a space over its one letter; Down to the hit points; Keep.
        Press((char)72, extended: true);
        Press((char)72, extended: true);
        Press(' ');
        Press((char)80, extended: true);
        Press('K');
        Assert.False(host.Kept);
        Assert.True(screen.IsOpen);

        // Back to the name, a letter at its start, and Keep.
        Press((char)72, extended: true);
        Press((char)75, extended: true);
        Press('B');
        Press((char)80, extended: true);
        Press('K');

        Assert.True(host.Kept);
        Assert.False(screen.IsOpen);
    }
}
