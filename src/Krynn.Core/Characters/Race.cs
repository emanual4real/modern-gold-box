namespace Krynn.Core.Characters;

/// <summary>
/// The race ids of the Krynn games (CoK and DKK includes/c_race.pas and gdconsts.pas raceNames are identical).
/// Silvanesti and Qualinesti Elves, Mountain and Hill Dwarves and Kender are Krynn-world races
/// (user decision 2026-12-23: Krynn.Core only); the enum lives here so no other layer names them.
/// </summary>
public enum Race : sbyte
{
    SilvanestiElf = 0,
    QualinestiElf = 1,
    HalfElf = 2,
    MountainDwarf = 3,
    HillDwarf = 4,
    Kender = 5,
    Human = 6,
    Monster = 7,
}
