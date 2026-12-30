namespace ModernGoldBox.Core.Characters;

/// <summary>The words the games share about a character.</summary>
public static class CharacterWords
{
    /// <summary>By gender number.</summary>
    public static IReadOnlyList<string> Genders { get; } = ["Male", "Female"];

    /// <summary>By alignment number, 0 to 8.</summary>
    public static IReadOnlyList<string> Alignments { get; } =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good", "True Neutral", "Neutral Evil", "Chaotic Good",
        "Chaotic Neutral", "Chaotic Evil"
    ];

    /// <summary>By <see cref="CreatureStatus"/> number.</summary>
    public static IReadOnlyList<string> Statuses { get; } =
        ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

    /// <summary>The percentile of an 18 strength as the sheet writes it: two digits, and 100 as 00.</summary>
    public static string ExceptionalStrength(int percentile) => (percentile % 100).ToString("00");

    /// <summary>The damage as the sheet writes it (viewchar.pas:282-286, OVL19.PAS:252-258): "1d8", "1d8+2" or "1d8-1".</summary>
    public static string Damage(int rolls, int dice, int modifier) => modifier switch
    {
        > 0 => $"{rolls}d{dice}+{modifier}",
        < 0 => $"{rolls}d{dice}-{-modifier}",
        _ => $"{rolls}d{dice}",
    };
}
