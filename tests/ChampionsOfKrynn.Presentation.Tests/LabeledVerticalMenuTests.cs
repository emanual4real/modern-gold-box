using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class LabeledVerticalMenuTests
{
    [Fact]
    public void OpeningOnALeadingLabelHighlightsThePagesLastLine()
    {
        // menucore.pas:MenuVertical lines 668-669: Inc(idx) then
        // MoveLine(False) puts idx back on member 0, a label, and
        // SkipLabels (lines 582-590) wraps up to the page's last line.
        // SOURCE DEFECT: the highlight starts on the last spell.
        var menu = new LabeledVerticalMenu(Members(1, 3), 18);

        Assert.Equal(3, menu.Selection);
        Assert.Equal(0, menu.FirstVisible);
        Assert.Equal(" Exit", menu.CommandText);
    }

    [Fact]
    public void LinesWrapWithinThePageAndSkipLabels()
    {
        // MoveLine (lines 614-634) and SkipLabels (lines 568-591) over
        // [label, a, b, c]: down from c wraps to the label, then to a;
        // up from a reaches the label, then wraps to c.
        var menu = new LabeledVerticalMenu(Members(1, 3), 18);

        menu.MoveLine(down: true);
        Assert.Equal(1, menu.Selection);
        menu.MoveLine(down: true);
        Assert.Equal(2, menu.Selection);
        menu.MoveLine(down: false);
        Assert.Equal(1, menu.Selection);
        menu.MoveLine(down: false);
        Assert.Equal(3, menu.Selection);
    }

    [Fact]
    public void PrevShowsWhenOnlyTheLeadingLabelLiesAbovePage()
    {
        // DECIDED (user, 2026-12-23): menucore.pas:689 hides Prev at firstVisibleIndex = 1 under one label, stranding the label above
        // the page. A list one row longer than the page, turned down, starts at 1; Prev must show and page back to 0.
        var menu = new LabeledVerticalMenu(Members(1, 18), 18);

        menu.MovePage(down: true);
        Assert.Equal(1, menu.FirstVisible);
        Assert.Contains("Prev", menu.CommandText);

        menu.MovePage(down: false);
        Assert.Equal(0, menu.FirstVisible);
        Assert.DoesNotContain("Prev", menu.CommandText);
    }

    [Fact]
    public void PagesTurnKeepingTheRowAndOfferNextAndPrev()
    {
        // 20 members, 18 rows: [label, 9 spells, label, 9 spells].
        var members = Members(1, 9).Concat(Members(1, 9)).ToArray();
        var menu = new LabeledVerticalMenu(members, 18);

        // Opens on the page's last line, member 17 (lines 582-590).
        Assert.Equal(17, menu.Selection);
        // Line 676: 20 - 18 > 0 offers Next; line 680: 0 > 1 is false.
        Assert.Equal(" Next Exit", menu.CommandText);

        // MovePage down (lines 598-602): 0 + 18 clamps to 20 - 18 = 2,
        // and the highlight keeps its row: 2 + 17 = 19.
        menu.MovePage(down: true);
        Assert.Equal(2, menu.FirstVisible);
        Assert.Equal(19, menu.Selection);
        Assert.Equal(" Prev Exit", menu.CommandText);
        Assert.Equal(18, menu.VisibleMembers.Count);

        // MovePage up (lines 603-606): 2 - 18 clamps to 0; row 17 again.
        menu.MovePage(down: false);
        Assert.Equal(0, menu.FirstVisible);
        Assert.Equal(17, menu.Selection);
    }

    [Fact]
    public void AnEmptyListIsRejected()
    {
        Assert.Throws<ArgumentException>(
            () => new LabeledVerticalMenu([], 18));
    }

    private static LabeledVerticalMenuMember[] Members(
        int labels,
        int choices) =>
        Enumerable.Range(0, labels)
            .Select(index => new LabeledVerticalMenuMember(
                $"{index + 1}st Level",
                IsLabel: true))
            .Concat(Enumerable.Range(0, choices)
                .Select(index => new LabeledVerticalMenuMember(
                    $"  Spell {index}",
                    IsLabel: false)))
            .ToArray();
}
