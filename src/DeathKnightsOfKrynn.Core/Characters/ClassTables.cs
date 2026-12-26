namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>
/// The class tables of GDConsts (gdconsts.pas, DKK), generated from the Pascal. Each array is indexed by the Pascal index minus
/// the first index named in its comment.
/// </summary>
public static class ClassTables
{
    /// <summary>GDConsts.thac0Table: array[0..7, 0..18].</summary>
    public static readonly byte[][] Thac0 = Krynn.Core.Characters.KrynnClassTables.Thac0;

    /// <summary>GDConsts.classMaskBits: array[0..7].</summary>
    public static readonly byte[] ClassMaskBits = [.. Krynn.Core.Characters.KrynnNames.ClassMaskBits];

    /// <summary>GDConsts.trainingClassBits: array[0..7].</summary>
    public static readonly byte[] TrainingClassBits = Krynn.Core.Characters.KrynnClassTables.TrainingClassBits;

    /// <summary>GDConsts.firstFixedHpLevel: array[0..7].</summary>
    public static readonly byte[] FirstFixedHpLevel = Krynn.Core.Characters.KrynnClassTables.FirstFixedHpLevel;

    /// <summary>GDConsts.firstLevelHitDice: array[0..7].</summary>
    public static readonly byte[] FirstLevelHitDice = Krynn.Core.Characters.KrynnClassTables.FirstLevelHitDice;

    /// <summary>GDConsts.hitDieSides: array[0..7].</summary>
    public static readonly byte[] HitDieSides = Krynn.Core.Characters.KrynnClassTables.HitDieSides;

    /// <summary>GDConsts.constitutionHitPointTable: array[3..25].</summary>
    public static readonly sbyte[] ConstitutionHitPoints = [
    -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2];

    /// <summary>GDConsts.thiefSkillBase: array[1..18, 1..8].</summary>
    public static readonly byte[][] ThiefSkillBase = Krynn.Core.Characters.KrynnClassTables.ThiefSkillBase;

    /// <summary>GDConsts.thiefSkillRaceAdjust: array[0..6, 1..8].</summary>
    public static readonly sbyte[][] ThiefSkillRaceAdjust = Krynn.Core.Characters.KrynnClassTables.ThiefSkillRaceAdjust;

    /// <summary>GDConsts.thiefSkillDexterityAdjust: array[9..19, 1..5].</summary>
    public static readonly sbyte[][] ThiefSkillDexterityAdjust = Krynn.Core.Characters.KrynnClassTables.ThiefSkillDexterityAdjust;

    /// <summary>GDConsts.savingThrows: array[0..7, 1..18, 0..4].</summary>
    public static readonly byte[][][] SavingThrows = Krynn.Core.Characters.KrynnClassTables.SavingThrows;

    /// <summary>GDConsts.spellsByLevel: array[1..3, 1..8, 1..10].</summary>
    public static readonly byte[][][] SpellsByLevel = [
    [[1, 3, 5, 6, 8, 0, 0, 0, 0, 0], [22, 23, 24, 25, 26, 27, 28, 0, 0, 0],
    [37, 39, 41, 42, 43, 0, 0, 0, 0, 0], [67, 70, 58, 69, 0, 0, 0, 0, 0, 0],
    [71, 73, 74, 75, 0, 0, 0, 0, 0, 0], [53, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    [7, 17, 0, 0, 0, 0, 0, 0, 0, 0], [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]],
    [[10, 11, 14, 15, 16, 18, 19, 21, 0, 0], [29, 34, 33, 0, 0, 0, 0, 0, 0, 0],
    [46, 47, 49, 51, 52, 54, 0, 0, 0, 0], [85, 87, 81, 82, 86, 88, 89, 100, 0, 0],
    [91, 92, 93, 94, 0, 0, 0, 0, 0, 0], [56, 63, 0, 0, 0, 0, 0, 0, 0, 0],
    [108, 110, 0, 0, 0, 0, 0, 0, 0, 0], [111, 112, 113, 114, 0, 0, 0, 0, 0, 0]],
    [[9, 11, 12, 15, 18, 19, 20, 0, 0, 0], [29, 30, 31, 32, 34, 35, 0, 0, 0, 0],
    [45, 47, 48, 50, 51, 55, 0, 0, 0, 0], [85, 87, 83, 84, 0, 0, 0, 0, 0, 0],
    [90, 98, 0, 0, 0, 0, 0, 0, 0, 0], [56, 60, 66, 72, 0, 0, 0, 0, 0, 0],
    [108, 109, 110, 0, 0, 0, 0, 0, 0, 0], [114, 0, 0, 0, 0, 0, 0, 0, 0, 0]]];

    public static readonly Krynn.Core.Characters.ClassProgressionRow[] ClassProgression = Krynn.Core.Characters.KrynnClassTables.ClassProgression;
}
