namespace Krynn.Core.Combat;

/// <summary>The eight facings, clockwise from north (c_dir.pas NORTH to NORTHWEST, the same in CoK and DKK).</summary>
public enum CombatFacing : byte
{
    North = 0,
    NorthEast = 1,
    East = 2,
    SouthEast = 3,
    South = 4,
    SouthWest = 5,
    West = 6,
    NorthWest = 7,
}
