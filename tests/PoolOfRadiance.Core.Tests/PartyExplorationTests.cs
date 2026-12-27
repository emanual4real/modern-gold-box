using ModernGoldBox.Core;
using PoolOfRadiance.Core.Exploration;

namespace PoolOfRadiance.Core.Tests;

public sealed class PartyExplorationTests
{
    private static PartyExploration Party(byte kind = 1) => new((_, _, _) => kind);

    // OVL11.PAS:91-93.
    [Fact]
    public void StartsAtTheDocksFacingWest()
    {
        var party = Party();

        Assert.Equal((15, 1, 6), (party.Column, party.Row, party.Facing));
    }

    // OVL14.PAS:HandleWildernessKeys: K adds 6, M adds 2, P adds 4, all modulo 8.
    [Fact]
    public void Turns()
    {
        var party = Party();

        party.TurnLeft();
        Assert.Equal(4, party.Facing);
        party.TurnRight();
        Assert.Equal(6, party.Facing);
        party.TurnAround();
        Assert.Equal(2, party.Facing);
    }

    // OVL14.PAS:MoveParty: AdvanceGameClock(1, 1), or (1, 2) while searching.
    [Fact]
    public void AStepTakesAMinuteOrTenWhileSearching()
    {
        var party = Party();

        Assert.Equal(StepResult.Moved, party.Forward());
        party.ToggleSearch();
        party.Forward();

        Assert.Equal(13, party.Column);
        Assert.Equal(1, party.Clock[GameClockUnit.Minute]);
        Assert.Equal(1, party.Clock[GameClockUnit.TenMinutes]);
    }

    // OVL14.PAS:DoWildernessMenu: only a kind 1 side lets the party through without a command.
    [Theory]
    [InlineData(0, StepResult.Wall)]
    [InlineData(2, StepResult.Locked)]
    [InlineData(3, StepResult.Locked)]
    public void WallsAndLockedDoorsStopTheParty(byte kind, StepResult expected)
    {
        var party = Party(kind);

        Assert.Equal(expected, party.Forward());
        Assert.Equal(15, party.Column);
        Assert.Equal(0, party.Clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void StaysOnTheMap()
    {
        var party = Party();
        party.TurnAround();

        Assert.Equal(StepResult.LeftMap, party.Forward());
        Assert.Equal(15, party.Column);
    }
}
