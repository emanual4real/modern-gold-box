using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class TextWindowPagerTests
{
    [Fact]
    public void PagesWrappedTextAndAdvancesInOrder()
    {
        var pager = new TextWindowPager(4, 2);

        Assert.True(
            pager.Write(
                "one two three four five"));
        Assert.Equal(
            "one\ntwo",
            pager.CurrentPage);

        Assert.True(pager.Advance());
        Assert.Equal(
            "thre\ne",
            pager.CurrentPage);

        Assert.True(pager.Advance());
        Assert.Equal(
            "four\nfive",
            pager.CurrentPage);
        Assert.False(pager.Advance());
    }

    [Fact]
    public void ClearAndNewLineFollowSourceCursorBehavior()
    {
        var pager = new TextWindowPager(12, 2);

        pager.Write("first");
        pager.NewLine();
        pager.Write("second");
        Assert.Equal(
            "first\nsecond",
            pager.CurrentPage);

        pager.Write(
            " replacement",
            clearFirst: true);
        Assert.Equal(
            "replacement",
            pager.CurrentPage);
    }
}
