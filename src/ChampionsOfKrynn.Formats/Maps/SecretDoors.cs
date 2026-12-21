namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// One side of a map cell that a script's secret-door check guards. The
/// check has succeeded once <see cref="Flag"/> has a bit of
/// <see cref="Mask"/> set.
/// </summary>
public sealed record SecretDoor(
    byte MapId,
    int X,
    int Y,
    MapFacing Facing,
    ushort Flag,
    byte Mask);

/// <summary>
/// The secret-door checks of the CoK scripts. The engine has no notion of a
/// secret door: each script tests the party's cell and remembers success in
/// a variable of its own, so the sides are listed here. A door drawn as a
/// wall on both sides is listed once for each side.
/// </summary>
public static class SecretDoors
{
    public static IReadOnlyList<SecretDoor> All { get; } =
    [
        // ECL2 script 48: the step checks at $8238-$82DC.
        new(48, 7, 7, MapFacing.North, 0x4C68, 0x20),
        new(48, 8, 7, MapFacing.North, 0x4C68, 0x20),
        new(48, 8, 5, MapFacing.East, 0x4C68, 0x40),
        new(48, 9, 2, MapFacing.North, 0x4C68, 0x80),
        new(48, 8, 1, MapFacing.West, 0x4C6B, 0x01),
        new(48, 5, 0, MapFacing.West, 0x4C6B, 0x02),
        // ECL2 script 49, $88FD-$893E.
        new(49, 15, 8, MapFacing.East, 0x4C6F, 0xFF),
        // ECL2 script 49, $8FE1-$9098, the illusionary wall.
        new(49, 4, 10, MapFacing.North, 0x4C71, 0xFF),
        new(49, 4, 9, MapFacing.South, 0x4C71, 0xFF),
        // ECL2 script 68, $97FA-$9831.
        new(68, 0, 9, MapFacing.East, 0x4C07, 0x01),
        new(68, 1, 9, MapFacing.West, 0x4C07, 0x01),
    ];

    public static SecretDoor? Find(byte mapId, int x, int y, MapFacing facing) =>
        All.FirstOrDefault(door =>
            door.MapId == mapId &&
            door.X == x &&
            door.Y == y &&
            door.Facing == facing);
}
