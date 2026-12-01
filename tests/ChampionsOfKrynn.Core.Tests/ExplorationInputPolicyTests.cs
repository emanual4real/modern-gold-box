using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ExplorationInputPolicyTests
{
    [Theory]
    [InlineData(
        ExplorationInput.Up,
        Exploration3DInputAction.MoveForward)]
    [InlineData(
        ExplorationInput.Down,
        Exploration3DInputAction.TurnAround)]
    [InlineData(
        ExplorationInput.Left,
        Exploration3DInputAction.TurnLeft)]
    [InlineData(
        ExplorationInput.Right,
        Exploration3DInputAction.TurnRight)]
    public void ThreeDimensionalDirectionMapsToSourceAction(
        ExplorationInput input,
        Exploration3DInputAction expected)
    {
        var state = new ExplorationMenuState();
        state.EnterMovementMode();

        var result = ExplorationInputPolicy.Resolve3D(
            state,
            input);

        Assert.True(result.Finished);
        Assert.Equal(expected, result.Action);
    }

    [Fact]
    public void ExitReturnsToCommandMode()
    {
        var state = new ExplorationMenuState();
        state.EnterMovementMode();

        var result = ExplorationInputPolicy.ResolveOverland(
            state,
            ExplorationInput.Exit);

        Assert.False(result.Finished);
        Assert.Equal(
            ExplorationMenuMode.Commands,
            state.Mode);
    }

    [Theory]
    [InlineData(ExplorationInput.Up, OverlandFacing.North)]
    [InlineData(ExplorationInput.PageUp, OverlandFacing.NorthEast)]
    [InlineData(ExplorationInput.Right, OverlandFacing.East)]
    [InlineData(ExplorationInput.PageDown, OverlandFacing.SouthEast)]
    [InlineData(ExplorationInput.Down, OverlandFacing.South)]
    [InlineData(ExplorationInput.End, OverlandFacing.SouthWest)]
    [InlineData(ExplorationInput.Left, OverlandFacing.West)]
    [InlineData(ExplorationInput.Home, OverlandFacing.NorthWest)]
    public void DirectionFinishesMenuWithSourceFacing(
        ExplorationInput input,
        OverlandFacing expected)
    {
        var state = new ExplorationMenuState();
        state.EnterMovementMode();

        var result = ExplorationInputPolicy.ResolveOverland(
            state,
            input);

        Assert.True(result.Finished);
        Assert.True(result.MovementRequested);
        Assert.Equal(expected, result.Facing);
    }
}
