namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed record ExplorationViewport(
    byte FrontWall,
    int FrontDistance,
    byte LeftWall,
    byte RightWall);
