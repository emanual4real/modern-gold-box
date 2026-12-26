namespace Krynn.Core.Characters;

/// <summary>
/// The class tables that Champions of Krynn and Death Knights of Krynn keep the same (docs/krynn/dkk/compare/classcal.md: "The THAC0 table
/// matches for levels 0 to 12", "The base table matches for levels 1 to 12, and both adjustment tables match"). Death Knights of
/// Krynn's tables run to level 18; Champions of Krynn reads only the first 12 levels.
/// </summary>
public static class KrynnClassTables
{
    /// <summary>GDConsts.thac0Table: array[0..7, 0..18].</summary>
    public static readonly byte[][] Thac0 = [
    [40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46, 46, 46, 48, 48, 48, 50, 50, 50],
    [40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46, 46, 46, 48, 48, 48, 50, 50, 50],
    [39, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 56],
    [40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 56],
    [40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 56],
    [39, 39, 39, 39, 39, 39, 41, 41, 41, 41, 41, 43, 43, 43, 43, 43, 44, 44, 44],
    [40, 40, 40, 40, 40, 41, 41, 41, 41, 44, 44, 44, 44, 45, 45, 45, 45, 46, 46],
    [40, 40, 40, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 56]];

    // The four class hit point tables, each array[0..7] by class. CoK's gdconsts.pas names them classBits (945-946, its first 8),
    // hitDiceLimit (948-949), hpDice (281-282) and hpSides (284-285).

    /// <summary>GDConsts.trainingClassBits: each class's bit in a training or class mask.</summary>
    public static readonly byte[] TrainingClassBits = [0x02, 0x02, 0x08, 0x10, 0x20, 0x01, 0x04, 0x10];

    /// <summary>GDConsts.firstFixedHpLevel: the first level that gives fixed hit points instead of a die.</summary>
    public static readonly byte[] FirstFixedHpLevel = [10, 15, 10, 10, 11, 12, 11, 10];

    /// <summary>GDConsts.firstLevelHitDice: the dice rolled at level 1.</summary>
    public static readonly byte[] FirstLevelHitDice = [2, 1, 1, 1, 2, 1, 1, 2];

    /// <summary>GDConsts.hitDieSides.</summary>
    public static readonly byte[] HitDieSides = [8, 8, 10, 10, 8, 4, 6, 10];

    /// <summary>GDConsts.thiefSkillBase: array[1..18, 1..8].</summary>
    public static readonly byte[][] ThiefSkillBase = [
    [30, 25, 20, 15, 10, 10, 85, 0], [35, 29, 25, 21, 15, 10, 86, 0],
    [40, 33, 30, 27, 20, 15, 87, 0],
    [45, 37, 35, 33, 25, 15, 88, 20], [50, 42, 40, 40, 31, 20, 90, 25],
    [55, 47, 45, 47, 37, 20, 92, 30],
    [60, 52, 50, 55, 43, 25, 94, 35], [65, 57, 55, 62, 49, 25, 96, 40],
    [70, 62, 60, 70, 56, 30, 98, 45],
    [80, 67, 65, 78, 63, 30, 99, 50], [90, 72, 70, 86, 70, 35, 99, 60],
    [100, 77, 75, 94, 77, 35, 99, 65],
    [105, 82, 80, 99, 85, 40, 99, 70], [110, 87, 85, 99, 93, 40, 99, 75],
    [115, 92, 90, 99, 99, 50, 99, 80],
    [125, 97, 95, 99, 99, 50, 99, 80], [125, 99, 99, 99, 99, 55, 99, 80],
    [125, 99, 99, 99, 99, 55, 99, 80]];

    /// <summary>GDConsts.thiefSkillRaceAdjust: array[0..6, 1..8].</summary>
    public static readonly sbyte[][] ThiefSkillRaceAdjust = [
    [0, 10, 15, 0, 0, 0, -10, -5], [5, -5, 0, 5, 10, 5, 0, 0], [0, 5, 10, 5, 5, 10, -15, 0],
    [10, 0, 0, 0, 5, 0, 0, 0], [5, 5, 5, 10, 15, 5, -15, -5],
    [-5, 5, 5, 0, 0, 5, 5, -10], [0, 0, 0, 0, 0, 0, 0, 0]];

    /// <summary>GDConsts.thiefSkillDexterityAdjust: array[9..19, 1..5].</summary>
    public static readonly sbyte[][] ThiefSkillDexterityAdjust = [
    [-15, -10, -10, -20, -10], [-19, -5, -10, -15, -5], [-5, 0, -5, -10, 0], [0, 0, 0, -5, 0], [0, 0, 0, 0, 0],
    [0, 0, 0, 0, 0], [0, 0, 0, 0, 0],
    [0, -5, 0, 0, 0], [5, 10, 0, 5, 5], [10, 15, 5, 10, 10], [15, 20, 10, 12, 12]];
}
