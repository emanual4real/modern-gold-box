using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// The view rules for computer-controlled creatures: combatai.pas:443-455
/// AiMoveStep with cbtmap.pas:427-430 SetCreatureFacing and
/// cbtacts.pas:416-428 CombatMoveCreature, and combatai.pas:558-560 before
/// an attack. Every case starts from the view centred on (10, 10), cells
/// 7-13 on each axis.
/// </summary>
public sealed class CombatComputerViewRulesTests
{
    // Line 443-445: an enemy with no tile in view is not drawn, and the
    // view stays.
    [Fact]
    public void EnemyStepOutOfViewIsNotDrawn()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForMove(
            viewport,
            new(20, 10),
            new(19, 10),
            iconSize: 1,
            partySide: false);

        Assert.False(drawn);
        Assert.Equal((7, 7), (viewport.OriginX, viewport.OriginY));
    }

    // A party-side creature is always drawn: SetCreatureFacing scrolls to
    // its cell (20 is beyond the delta-3 box 7-13, centre 20, origin 17),
    // and the cell it enters, 19, is then within the box.
    [Fact]
    public void PartySideStepOutOfViewScrollsToTheMover()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForMove(
            viewport,
            new(20, 10),
            new(19, 10),
            iconSize: 1,
            partySide: true);

        Assert.True(drawn);
        Assert.Equal((17, 7), (viewport.OriginX, viewport.OriginY));
    }

    // cbtacts.pas:418-420: entering column 14, outside the view, first
    // scrolls to the cell left (13) with delta 2 (box 8-12: centre 13,
    // origin 10); the delta-3 scroll to 14 then holds (box 10-16). A
    // single delta-3 scroll to 14 would have given origin 11.
    [Fact]
    public void StepOutOfTheViewFirstScrollsToTheCellLeft()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForMove(
            viewport,
            new(13, 10),
            new(14, 10),
            iconSize: 1,
            partySide: false);

        Assert.True(drawn);
        Assert.Equal((10, 7), (viewport.OriginX, viewport.OriginY));
    }

    // cbtmap.pas:427-430: a 2-wide icon at (6, 10) shows only its tile in
    // column 7, so it is drawn, and SetCreatureFacing scrolls to (6, 10)
    // with delta 3 (centre 6, origin 3) because it is not wholly in view.
    [Fact]
    public void PartlyVisibleIconIsScrolledIntoViewBeforeTheStep()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForMove(
            viewport,
            new(6, 10),
            new(7, 10),
            iconSize: 3,
            partySide: false);

        Assert.True(drawn);
        Assert.Equal((3, 7), (viewport.OriginX, viewport.OriginY));
    }

    // Line 444: a fleeing enemy's step with GDVars.inRange left True by an
    // earlier pass (lines 499-503) is drawn though no tile is in view;
    // SetCreatureFacing scrolls to (20, 10) (centre 20, origin 17).
    [Fact]
    public void StaleInRangeDrawsAnEnemyStepOutOfView()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForMove(
            viewport,
            new(20, 10),
            new(19, 10),
            iconSize: 1,
            partySide: false,
            staleInRange: true);

        Assert.True(drawn);
        Assert.Equal((17, 7), (viewport.OriginX, viewport.OriginY));
    }

    // combatai.pas:558-560: ScrollView(attacker, 2, DirTowardTarget) aims
    // one cell east of (13, 10): 14 lies outside the delta-2 box 8-12, so
    // the centre moves to 14 (origin 11).
    [Fact]
    public void AttackScrollsToTheCellTowardTheTarget()
    {
        var viewport = Centred();

        CombatComputerViewRules.ScrollForAttack(
            viewport,
            new(13, 10),
            new(15, 10));

        Assert.Equal((11, 7), (viewport.OriginX, viewport.OriginY));
    }

    // Within the delta-2 box (9, 9 for a north-west target) the view stays.
    [Fact]
    public void AttackInsideTheDeltaBoxKeepsTheView()
    {
        var viewport = Centred();

        CombatComputerViewRules.ScrollForAttack(
            viewport,
            new(10, 10),
            new(5, 5));

        Assert.Equal((7, 7), (viewport.OriginX, viewport.OriginY));
    }

    // Toward the arena corner the centre stops 3 cells inside the arena
    // (cbtmap.pas:359-366), origin (0, 0).
    [Fact]
    public void AttackTowardTheCornerStopsAtTheArenaEdge()
    {
        var viewport = Centred();

        CombatComputerViewRules.ScrollForAttack(
            viewport,
            new(1, 1),
            new(0, 0));

        Assert.Equal((0, 0), (viewport.OriginX, viewport.OriginY));
    }

    // The split for a step after attacks of opportunity: the facing part
    // leaves the view alone for a mover wholly in view, and the step part
    // then gives the same view as ScrollForMove (cbtacts.pas:418-420:
    // delta 2 to column 13, then delta 3 to 14, origin 10).
    [Fact]
    public void FacingThenStepMatchesScrollForMove()
    {
        var viewport = Centred();

        var drawn = CombatComputerViewRules.ScrollForFacing(
            viewport,
            new(13, 10),
            iconSize: 1,
            partySide: false);
        Assert.True(drawn);
        Assert.Equal((7, 7), (viewport.OriginX, viewport.OriginY));
        CombatComputerViewRules.ScrollForStep(
            viewport,
            new(13, 10),
            new(14, 10));

        Assert.Equal((10, 7), (viewport.OriginX, viewport.OriginY));
    }

    [Fact]
    public void FacingPartForAnEnemyOutOfViewIsNotDrawn()
    {
        var viewport = Centred();

        Assert.False(CombatComputerViewRules.ScrollForFacing(
            viewport,
            new(20, 10),
            iconSize: 1,
            partySide: false));
        Assert.Equal((7, 7), (viewport.OriginX, viewport.OriginY));
    }

    private static CombatViewportState Centred()
    {
        var viewport = new CombatViewportState();
        viewport.Initialize(new(10, 10));
        return viewport;
    }
}
