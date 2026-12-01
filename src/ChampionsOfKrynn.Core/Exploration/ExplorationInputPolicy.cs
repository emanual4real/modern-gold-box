namespace ChampionsOfKrynn.Core.Exploration;

public static class ExplorationInputPolicy
{
    public static ExplorationInputResult ResolveOverland(
        ExplorationMenuState state,
        ExplorationInput input)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.HandlesMovementInput)
        {
            return new(false, false);
        }

        if (input == ExplorationInput.Exit)
        {
            state.ExitMovementMode();
            return new(false, false);
        }

        var facing = input switch
        {
            ExplorationInput.Up => OverlandFacing.North,
            ExplorationInput.PageUp => OverlandFacing.NorthEast,
            ExplorationInput.Right => OverlandFacing.East,
            ExplorationInput.PageDown => OverlandFacing.SouthEast,
            ExplorationInput.Down => OverlandFacing.South,
            ExplorationInput.End => OverlandFacing.SouthWest,
            ExplorationInput.Left => OverlandFacing.West,
            ExplorationInput.Home => OverlandFacing.NorthWest,
            _ => (OverlandFacing?)null,
        };
        return facing is null
            ? new(false, false)
            : new(true, true, facing);
    }
}
