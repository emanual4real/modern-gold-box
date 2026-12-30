namespace ModernGoldBox.Core.Characters;

/// <summary>
/// What a Paladin and a Ranger need and get, from DKK (gdconsts.pas:classStatMinimums, classcal.pas:RecalcClassStats).
/// Pool of Radiance uses them for the two classes it adds.
/// </summary>
public static class PaladinRangerRules
{
    /// <summary>The lowest Strength, Intelligence, Wisdom, Dexterity, Constitution and Charisma.</summary>
    public static IReadOnlyList<byte> PaladinMinimums { get; } = [12, 9, 13, 6, 9, 17];

    public static IReadOnlyList<byte> RangerMinimums { get; } = [13, 13, 14, 6, 14, 6];

    /// <summary>The last Paladin level with the ordinary number of attacks.</summary>
    public const int PaladinExtraAttackAbove = 6;

    public const int RangerExtraAttackAbove = 7;
}
