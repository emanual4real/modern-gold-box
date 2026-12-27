using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// CoK chargen.pas:1811-1816, DKK 1766-1778: viewchar.pas:SpellMenu(4, 4) repeats until a spell is chosen or the list is empty.
public sealed class TrainingScreenTests
{
    private const char Up = (char)72;

    [Fact]
    public void TheCursorStartsOnTheLastSpellOfThePage()
    {
        // menucore.pas (CoK 668-669, DKK 800-820): up and down again from row 0, a heading, lands on the page's last line.
        var (screen, host, canvas) = Open(spells: 3);

        screen.PressKey(canvas, '\r', false);

        Assert.Equal(2, host.Learned);
        Assert.False(screen.IsOpen);
    }

    [Fact]
    public void EscapeLeavesTheListUpWithTheCursorKept()
    {
        var (screen, host, canvas) = Open(spells: 3);

        screen.PressKey(canvas, Up, true);
        screen.PressKey(canvas, (char)27, false);
        Assert.Null(host.Learned);
        Assert.True(screen.ShowsSpellList);
        screen.PressKey(canvas, 'L', false);

        Assert.Equal(1, host.Learned);
    }

    [Fact]
    public void NoSpellToChooseEndsTheScreen()
    {
        var (screen, host, _) = Open(spells: 0);

        Assert.False(screen.IsOpen);
        Assert.Null(host.Learned);
    }

    // PoR OVL16.PAS:1243-1247.
    [Fact]
    public void ACharacterWhoCannotPayIsRefused()
    {
        var (screen, host, canvas) = Open(spells: 0, TrainingRefusal.CannotPay);

        screen.Advance(canvas, 1000);

        Assert.False(screen.IsOpen);
        Assert.False(host.Levelled);
    }

    private static (TrainingScreen Screen, Host Host, IndexedCanvas Canvas) Open(int spells, TrainingRefusal refusal = TrainingRefusal.None)
    {
        var canvas = new IndexedCanvas(320, 200);
        var host = new Host(spells, refusal);
        var screen = new TrainingScreen(new CanvasText(new byte[CanvasText.GlyphCount * 8]), InterfaceState.MainMenu, host);
        screen.Open(canvas);
        // "do you wish to train?" and the congratulations.
        screen.PressKey(canvas, 'Y', false);
        screen.Advance(canvas, 1000);
        return (screen, host, canvas);
    }

    private sealed class Host(int spells, TrainingRefusal refusal) : ITrainingHost
    {
        public int? Learned { get; private set; }

        public int NameLength => 3;

        public double MessageMilliseconds => 1;

        public TrainingOffer Plan() => new(refusal, ["2 Mage"]);

        public void DrawName(IndexedCanvas canvas, int column, int row)
        {
        }

        public bool Levelled { get; private set; }

        public bool LevelUp() => Levelled = true;

        public IReadOnlyList<VerticalMenuRow> LearnableSpells() =>
            spells == 0
                ? []
                : [new("1st Level", true), .. Enumerable.Range(0, spells).Select(spell => new VerticalMenuRow($"  Spell {spell}", false))];

        public void Learn(int entry) => Learned = entry;

        public void DrawSpellWindow(IndexedCanvas canvas)
        {
        }
    }
}
