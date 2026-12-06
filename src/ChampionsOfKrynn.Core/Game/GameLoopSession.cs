using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Game;

public sealed class GameLoopSession
{
    public GameLoopSession(
        GameLoopPhase initialPhase = GameLoopPhase.Camp)
    {
        if (!Enum.IsDefined(initialPhase) ||
            initialPhase == GameLoopPhase.Ended)
        {
            throw new ArgumentOutOfRangeException(nameof(initialPhase));
        }

        Phase = initialPhase;
    }

    public GameLoopPhase Phase { get; private set; }

    // The training hall's class mask, which the source keeps in the zone 1
    // word at $550 (types.pas:520-521). Zero means no training is offered.
    public ushort TrainingMask { get; set; }

    public GameLoopTransition BeginCharacterCreation()
    {
        RequirePhase(GameLoopPhase.MainMenu);
        return TransitionTo(GameLoopPhase.CharacterGeneration);
    }

    public GameLoopTransition ReturnToMainMenu()
    {
        RequirePhase(
            GameLoopPhase.CharacterGeneration,
            GameLoopPhase.Camp,
            GameLoopPhase.Exploration,
            GameLoopPhase.Combat,
            GameLoopPhase.PostCombat,
            GameLoopPhase.Ended);
        return TransitionTo(GameLoopPhase.MainMenu);
    }

    public GameLoopTransition BeginAdventuring()
    {
        RequirePhase(GameLoopPhase.MainMenu);
        TrainingMask = 0;
        return TransitionTo(GameLoopPhase.Exploration);
    }

    public GameLoopTransition EnterExploration()
    {
        RequirePhase(
            GameLoopPhase.Camp,
            GameLoopPhase.PostCombat);
        return TransitionTo(GameLoopPhase.Exploration);
    }

    public GameLoopTransition EnterCamp()
    {
        RequirePhase(
            GameLoopPhase.CharacterGeneration,
            GameLoopPhase.Exploration,
            GameLoopPhase.PostCombat);
        return TransitionTo(GameLoopPhase.Camp);
    }

    public GameLoopTransition StartCombat()
    {
        RequirePhase(GameLoopPhase.Exploration);
        return TransitionTo(GameLoopPhase.Combat);
    }

    public GameLoopTransition EnterPostCombat()
    {
        RequirePhase(GameLoopPhase.Combat);
        return TransitionTo(GameLoopPhase.PostCombat);
    }

    public GameLoopTransition CompletePostCombat(
        CombatOutcome outcome)
    {
        RequirePhase(GameLoopPhase.PostCombat);
        var next = outcome switch
        {
            CombatOutcome.PlayerVictory or
            CombatOutcome.Continuing or
            CombatOutcome.Draw or
            CombatOutcome.RoundLimit =>
                GameLoopPhase.Exploration,
            CombatOutcome.PlayerDefeat =>
                GameLoopPhase.MainMenu,
            _ => throw new ArgumentOutOfRangeException(
                nameof(outcome),
                outcome,
                "Unknown combat outcome."),
        };
        return TransitionTo(next);
    }

    public GameLoopTransition Quit()
    {
        if (Phase == GameLoopPhase.Ended)
        {
            throw new InvalidOperationException(
                "The game loop has already ended.");
        }

        return TransitionTo(GameLoopPhase.Ended);
    }

    private void RequirePhase(params GameLoopPhase[] allowed)
    {
        if (allowed.Contains(Phase))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Cannot transition from {Phase} through this operation.");
    }

    private GameLoopTransition TransitionTo(
        GameLoopPhase next)
    {
        var previous = Phase;
        Phase = next;
        return new(previous, next);
    }
}
