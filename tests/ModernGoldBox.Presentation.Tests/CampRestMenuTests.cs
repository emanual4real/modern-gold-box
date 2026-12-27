using ModernGoldBox.Core.Camp;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// CoK gametime.pas:CampRestMenu (279-332) and DKK 259-302: Rest Days Hours Mins Add Subtract Exit; Up and Down are Add and Subtract.
public sealed class CampRestMenuTests
{
    private sealed class Time : ICampRestTime
    {
        public List<string> Edits { get; } = [];
        public string DaysText => "00";
        public string HoursText => "01";
        public string MinutesText => "30";
        public void Add(CampRestField field) => Edits.Add("+" + field);
        public void Subtract(CampRestField field) => Edits.Add("-" + field);
    }

    private static (CampRestMenu Menu, Time Time, IndexedCanvas Canvas, HorizontalMenuView View) Open()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var view = new HorizontalMenuView(text, new HorizontalMenu());
        var time = new Time();
        var canvas = new IndexedCanvas(320, 200);
        var menu = new CampRestMenu(view, text, time);
        menu.Begin(canvas);
        return (menu, time, canvas, view);
    }

    private static CampRestChoice Press(CampRestMenu menu, IndexedCanvas canvas, HorizontalMenuView view, char key, bool extended)
    {
        var answer = view.PressKey(canvas, key, extended)!.Value;
        return menu.Answer(canvas, answer, view.Menu.ExtendedKey);
    }

    [Fact]
    public void RestAndExitEndTheMenu()
    {
        var (menu, _, canvas, view) = Open();
        Assert.Equal(CampRestChoice.Rest, Press(menu, canvas, view, 'R', false));
        menu.Begin(canvas);
        Assert.Equal(CampRestChoice.Exit, Press(menu, canvas, view, 'E', false));
        menu.Begin(canvas);
        Assert.Equal(CampRestChoice.Exit, Press(menu, canvas, view, (char)27, true));
    }

    [Fact]
    public void AddAndSubtractChangeTheFieldPickedByDaysHoursOrMins()
    {
        var (menu, time, canvas, view) = Open();

        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, 'A', false));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, 'H', false));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, 'S', false));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, 'D', false));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, 'A', false));

        Assert.Equal(["+Minutes", "-Hours", "+Days"], time.Edits);
    }

    [Fact]
    public void UpAndDownAreAddAndSubtractAndOtherExtendedKeysAreIgnored()
    {
        var (menu, time, canvas, view) = Open();

        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, (char)72, true));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, (char)80, true));
        Assert.Equal(CampRestChoice.Stay, Press(menu, canvas, view, (char)73, true));

        Assert.Equal(["+Minutes", "-Minutes"], time.Edits);
    }
}
