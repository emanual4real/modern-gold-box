namespace ChampionsOfKrynn.Core.Game;

public sealed record GameLoopTransition(
    GameLoopPhase Previous,
    GameLoopPhase Current);
