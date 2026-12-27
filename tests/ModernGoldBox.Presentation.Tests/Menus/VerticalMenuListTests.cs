using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests.Menus;

public sealed class VerticalMenuListTests
{
    private static VerticalMenuList List() =>
        new([new("Head", true), new("a"), new("b"), new("c"), new("d")], 3);

    // menucore.pas:MenuVertical 833-834: Inc(menuIndex), MoveLine(False); the cursor on a heading moves up past it, wrapping to the page's last row.
    [Fact]
    public void TheCursorLeavesAHeadingWhenTheMenuStarts()
    {
        var list = List();

        list.Begin(false);

        Assert.Equal(2, list.Index);
    }

    // menucore.pas:MoveLine 904-922 and SkipLabels 861-885: down wraps to the page's top, and a heading there is skipped.
    [Fact]
    public void MovingDownWrapsToTheTopAndSkipsTheHeading()
    {
        var list = List();
        list.Index = 2;

        list.MoveLine(true);

        Assert.Equal(1, list.Index);
    }

    // menucore.pas:MovePage 887-902: the page moves by its rows and stops at the end; the cursor keeps its place on the page.
    [Fact]
    public void ThePageStopsAtTheEndOfTheList()
    {
        var list = List();
        list.Index = 1;

        list.MovePage(true);

        Assert.Equal(2, list.Top);
        Assert.Equal(3, list.Index);
        Assert.False(list.HasNext);
        Assert.True(list.HasPrevious);
    }

    // menucore.pas:860-868: Next shows while more rows lie below the page; Prev when the page starts below the headings.
    [Fact]
    public void NextAndPrevFollowThePage()
    {
        var list = List();

        Assert.True(list.HasNext);
        Assert.False(list.HasPrevious);
    }

    // DECIDED (user, 2026-12-23): menucore.pas:865-868 hide Prev at top = 1 under one heading, stranding the heading above the page; Prev
    // shows whenever a row lies above the page, and paging up goes back to the start.
    [Fact]
    public void PrevShowsWhenOnlyAHeadingLiesAboveThePage()
    {
        var list = new VerticalMenuList([new("Head", true), new("a"), new("b"), new("c")], 3) { Top = 1 };

        Assert.True(list.HasPrevious);

        list.MovePage(false);

        Assert.Equal(0, list.Top);
        Assert.False(list.HasPrevious);
    }

    [Fact]
    public void ABlankedRowHasItsFirstAndLastNonBlank()
    {
        Assert.Equal(3, VerticalMenuList.FirstNonBlank("  ab "));
        Assert.Equal(4, VerticalMenuList.LastNonBlank("  ab "));
        Assert.Equal(3, VerticalMenuList.FirstNonBlank("   "));
        Assert.Equal(1, VerticalMenuList.LastNonBlank("   "));
    }

    // menucore.pas:LastLabelBefore 688-708.
    [Fact]
    public void TheLastHeadingBeforeARow()
    {
        var list = new VerticalMenuList([new("H1", true), new("a"), new("H2", true), new("b")], 2);

        Assert.Equal("H2", list.LastLabelBefore(4)!.Name);
        Assert.Equal("H1", list.LastLabelBefore(2)!.Name);
    }
}
