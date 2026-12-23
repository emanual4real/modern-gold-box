namespace Krynn.Core.Characters;

/// <summary>
/// The names and menu orders the Krynn games share (CoK and DKK gdconsts.pas
/// classNames, raceNames, alignmentNames and alignmentChoices are identical
/// except where a note says so).
/// </summary>
public static class KrynnNames
{
    /// <summary>Class names by class id, 0 to 16: the eight single classes, then the multi-classes.</summary>
    public static readonly IReadOnlyList<string> Classes =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief", "Knight", "Cleric/Fighter", "Cleric/Fighter/Mage",
        "Cleric/Ranger", "Cleric/Mage", "Cleric/Thief", "Fighter/Mage", "Fighter/Thief", "Fighter/Mage/Thief", "Mage/Thief",
    ];

    /// <summary>Race names by race id; the last, Monster, is not a player race.</summary>
    public static readonly IReadOnlyList<string> Races =
        ["Silvanesti Elf", "Qualinesti Elf", "Half-elf", "Mountain Dwarf", "Hill Dwarf", "Kender", "Human", "Monster"];

    /// <summary>Alignment names by alignment id, 0 to 8.</summary>
    public static readonly IReadOnlyList<string> Alignments =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good", "True Neutral", "Neutral Evil", "Chaotic Good",
        "Chaotic Neutral", "Chaotic Evil",
    ];

    /// <summary>The alignments a new character may pick (gdconsts.pas alignmentChoices): the six that are not evil.</summary>
    public static readonly IReadOnlyList<byte> AlignmentChoices = [0, 1, 3, 4, 6, 7];

    /// <summary>Gender names by gender id.</summary>
    public static readonly IReadOnlyList<string> Genders = ["Male", "Female"];

    /// <summary>The name of a class id, or null when the id has none.</summary>
    public static string? ClassName(int id) => (uint)id < (uint)Classes.Count ? Classes[id] : null;

    /// <summary>
    /// The bit each of the eight single classes sets in a character's class mask, which items test to see who may use them
    /// (classcal.pas RecalcClassStats classMaskTable in both games; the tables match).
    /// </summary>
    public static readonly IReadOnlyList<byte> ClassMaskBits = [0x02, 0x20, 0x08, 0x40, 0x80, 0x01, 0x04, 0x10];

    /// <summary>
    /// The alignment choices each class id allows, a bit per <see cref="AlignmentChoices"/> entry (DKK gdconsts.pas
    /// classAlignments, 2166). User decision 2026-12-23: both games use DKK's table. CoK's classAlignMask
    /// (gdconsts.pas:1035) gave Thief, Cleric/Thief, Fighter/Thief, Fighter/Mage/Thief and Mage/Thief $0E, without Chaotic Neutral.
    /// </summary>
    public static readonly IReadOnlyList<byte> ClassAlignmentMask =
        [0x3F, 0x3F, 0x3F, 0x01, 0x15, 0x3F, 0x2E, 0x01, 0x3F, 0x3F, 0x15, 0x3F, 0x2E, 0x3F, 0x2E, 0x2E, 0x2E];
}
