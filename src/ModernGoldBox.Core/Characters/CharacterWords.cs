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

    /// <summary>The percentile of an 18 strength as the sheet writes it: two digits, and 100 as 00.</summary>
    public static string ExceptionalStrength(int percentile) => (percentile % 100).ToString("00");
}
