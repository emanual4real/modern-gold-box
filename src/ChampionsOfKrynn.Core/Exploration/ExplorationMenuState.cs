namespace ChampionsOfKrynn.Core.Exploration;

public sealed class ExplorationMenuState
{
    public ExplorationMenuMode Mode { get; private set; }

    public void EnterMovementMode()
    {
        Mode = ExplorationMenuMode.Movement;
    }

    public void ExitMovementMode()
    {
        Mode = ExplorationMenuMode.Commands;
    }

    public bool HandlesMovementInput =>
        Mode == ExplorationMenuMode.Movement;
}
