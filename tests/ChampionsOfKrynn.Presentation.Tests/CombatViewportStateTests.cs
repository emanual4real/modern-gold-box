using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatViewportStateTests
{
    [Fact]
    public void InitializesSevenBySevenViewAroundCell()
    {
        var viewport = new CombatViewportState();

        viewport.Initialize(new(10, 10));

        Assert.Equal(7, viewport.OriginX);
        Assert.Equal(7, viewport.OriginY);
        Assert.True(
            viewport.Contains(
                new CombatPosition(10, 10)));
        Assert.False(
            viewport.Contains(
                new CombatPosition(6, 10)));
        Assert.Equal(
            (3, 3),
            viewport.ToView(
                new CombatPosition(10, 10)));
    }

    [Fact]
    public void HoldsViewInsideSourceDeltaThenScrollsToTarget()
    {
        var viewport = new CombatViewportState();
        viewport.Initialize(new(10, 10));

        Assert.False(
            viewport.ScrollTo(
                new CombatPosition(12, 10),
                3));
        Assert.True(
            viewport.ScrollTo(
                new CombatPosition(20, 10),
                3));
        Assert.Equal(17, viewport.OriginX);
        Assert.Equal(
            (2, 3),
            viewport.ToView(
                new CombatPosition(19, 10)));
    }

    [Fact]
    public void ClampsViewAtArenaEdges()
    {
        var viewport = new CombatViewportState();

        viewport.Initialize(
            new CombatPosition(0, 0));
        Assert.Equal(0, viewport.OriginX);
        Assert.Equal(0, viewport.OriginY);

        viewport.ScrollTo(
            new CombatPosition(
                CombatPosition.MaximumX,
                CombatPosition.MaximumY),
            0);
        Assert.Equal(43, viewport.OriginX);
        Assert.Equal(18, viewport.OriginY);
    }

    [Fact]
    public void DetectsPartiallyVisibleAndWholeIcons()
    {
        var viewport = new CombatViewportState();
        viewport.Initialize(new(3, 3));

        Assert.True(
            viewport.CombatIconVisible(
                new CombatPosition(6, 3),
                iconSize: 3,
                requireWholeIcon: false));
        Assert.False(
            viewport.CombatIconVisible(
                new CombatPosition(6, 3),
                iconSize: 3,
                requireWholeIcon: true));
    }
}
