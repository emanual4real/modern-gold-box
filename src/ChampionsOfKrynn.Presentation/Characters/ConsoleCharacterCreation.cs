using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class ConsoleCharacterCreation
{
    private static readonly Race[] Races =
    [
        Race.SilvanestiElf, Race.QualinestiElf, Race.HalfElf,
        Race.MountainDwarf, Race.HillDwarf, Race.Kender, Race.Human,
    ];

    private static readonly string[] RaceNames =
    [
        "Silvanesti Elf", "Qualinesti Elf", "Half-elf",
        "Mountain Dwarf", "Hill Dwarf", "Kender", "Human",
    ];

    private static readonly string[] ClassNames =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief",
        "Knight", "Cleric/Fighter", "Cleric/Fighter/Mage", "Cleric/Ranger",
        "Cleric/Mage", "Cleric/Thief", "Fighter/Mage", "Fighter/Thief",
        "Fighter/Mage/Thief", "Mage/Thief",
    ];

    private static readonly string[] DeityNames =
    [
        "None", "Paladine", "Majere", "Kiri-Jolith", "Mishakal",
        "Sirrion", "Reorx", "Shinare",
    ];

    private static readonly string[] AlignmentNames =
    [
        "Lawful Good", "Lawful Neutral", "Lawful Evil", "Neutral Good",
        "True Neutral", "Neutral Evil", "Chaotic Good", "Chaotic Neutral",
        "Chaotic Evil",
    ];

    public Character? Create(
        CharacterId id,
        IRandom random,
        TextReader input,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var raceChoice = ReadChoice(input, output, "Pick Race", RaceNames);
        if (raceChoice is null) return null;
        var race = Races[raceChoice.Value];

        var gender = ReadChoice(input, output, "Pick Gender", ["Male", "Female"]);
        if (gender is null) return null;

        var classes = CharacterRaceClassRules.For(race);
        var classChoice = ReadChoice(
            input, output, "Pick Class", classes.Select(c => ClassNames[(int)c]).ToArray());
        if (classChoice is null) return null;
        var characterClass = classes[classChoice.Value];

        sbyte deity = 0;
        if (characterClass is CharacterClass.Cleric or CharacterClass.ClericFighter or
            CharacterClass.ClericFighterMage or CharacterClass.ClericRanger or
            CharacterClass.ClericMage or CharacterClass.ClericThief)
        {
            sbyte[] deities = race is Race.MountainDwarf or Race.HillDwarf
                ? [6]
                : [1, 2, 3, 4, 5, 6, 7];
            var deityChoice = ReadChoice(
                input, output, "Pick God", deities.Select(d => DeityNames[d]).ToArray());
            if (deityChoice is null) return null;
            deity = deities[deityChoice.Value];
        }

        var alignments = CharacterCreationAlignmentRules.For(characterClass, deity);
        var alignmentChoice = ReadChoice(
            input, output, "Pick Alignment", alignments.Select(a => AlignmentNames[a]).ToArray());
        if (alignmentChoice is null) return null;

        string? name;
        while (true)
        {
            output.Write("Character name (1-15 characters; 0 cancels): ");
            name = input.ReadLine()?.Trim();
            if (name is null or "0") return null;
            if (name.Length is >= 1 and <= 15 &&
                name.All(character => character <= '\u00ff' && !char.IsControl(character)) &&
                SaveFileStem(name).Length > 0) break;
            output.WriteLine("Enter 1-15 Latin-1 characters, including an ASCII letter, digit, '-' or '_'.");
        }

        var request = new CharacterCreationRequest(
            id, name, race, characterClass, (sbyte)gender.Value, deity,
            alignments[alignmentChoice.Value],
            characterClass == CharacterClass.Knight ? new(1) : null);
        var character = new CharacterCreationService().Create(request, random);

        output.WriteLine($"{character.Identity.Name}:");
        foreach (var ability in Enum.GetValues<Ability>())
        {
            output.WriteLine($"  {ability}: {character.Abilities[ability].Current}");
        }
        output.WriteLine($"  Hit points: {character.CurrentHitPoints}/{character.MaximumHitPoints}");
        output.WriteLine("Rerolling and icon customization are not yet available.");

        while (true)
        {
            output.Write($"Save {character.Identity.Name}? (y/n): ");
            var answer = input.ReadLine()?.Trim();
            if (answer is null || answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                return null;
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                return character;
            output.WriteLine("Enter y or n.");
        }
    }

    internal static string SaveFileStem(string name) =>
        new string(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            .Take(8).ToArray()).ToUpperInvariant();

    private static int? ReadChoice(
        TextReader input,
        TextWriter output,
        string title,
        IReadOnlyList<string> choices)
    {
        output.WriteLine(title);
        for (var index = 0; index < choices.Count; index++)
        {
            output.WriteLine($"{index + 1}. {choices[index]}");
        }
        output.WriteLine("0. Cancel");

        while (true)
        {
            output.Write("> ");
            var line = input.ReadLine();
            if (line is null) return null;
            if (int.TryParse(line, out var selection))
            {
                if (selection == 0) return null;
                if (selection > 0 && selection <= choices.Count) return selection - 1;
            }
            output.WriteLine("Invalid selection.");
        }
    }
}
