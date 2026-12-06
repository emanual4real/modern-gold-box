namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed record ExplorationViewport(
    byte FrontWall,
    int FrontDistance,
    IReadOnlyList<byte> LeftWalls,
    IReadOnlyList<byte> RightWalls,
    IReadOnlyList<byte> NearFrontWalls,
    IReadOnlyList<byte> MidFrontWalls,
    byte FarLeftFrontWall,
    byte FarRightFrontWall)
{
    public byte LeftWall => LeftWalls[0];

    public byte RightWall => RightWalls[0];
}
