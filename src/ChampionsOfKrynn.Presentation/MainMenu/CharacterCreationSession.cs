using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class CharacterCreationSession
{
    private static readonly Race[] Races =
    [
        Race.SilvanestiElf,
        Race.QualinestiElf,
        Race.HalfElf,
        Race.MountainDwarf,
        Race.HillDwarf,
        Race.Kender,
        Race.Human,
    ];

    private static readonly string[] RaceNames =
    [
        "Silvanesti Elf",
        "Qualinesti Elf",
        "Half-elf",
        "Mountain Dwarf",
        "Hill Dwarf",
        "Kender",
        "Human",
    ];

    private static readonly string[] ClassNames =
    [
        "Cleric",
        "Druid",
        "Fighter",
        "Paladin",
        "Ranger",
        "Mage",
        "Thief",
        "Knight",
        "Cleric/Fighter",
        "Cleric/Fighter/Mage",
        "Cleric/Ranger",
        "Cleric/Mage",
        "Cleric/Thief",
        "Fighter/Mage",
        "Fighter/Thief",
        "Fighter/Mage/Thief",
        "Mage/Thief",
    ];

    private static readonly string[] DeityNames =
    [
        "None",
        "Paladine",
        "Majere",
        "Kiri-Jolith",
        "Mishakal",
        "Sirrion",
        "Reorx",
        "Shinare",
    ];

    private static readonly string[] AlignmentNames =
    [
        "Lawful Good",
        "Lawful Neutral",
        "Lawful Evil",
        "Neutral Good",
        "True Neutral",
        "Neutral Evil",
        "Chaotic Good",
        "Chaotic Neutral",
        "Chaotic Evil",
    ];

    private readonly CharacterId id;
    private readonly IRandom random;
    private readonly CharacterCreationService creation = new();
    private IReadOnlyList<CharacterClass> classes = [];
    private sbyte[] deities = [];
    private IReadOnlyList<sbyte> alignments = [];
    private Race race;
    private sbyte gender;
    private CharacterClass characterClass;
    private sbyte deity;
    private sbyte alignment;

    public CharacterCreationSession(
        CharacterId id,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        this.id = id;
        this.random = random;
    }

    public CharacterCreationStep Step { get; private set; }

    public int Selection { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Status { get; private set; } = string.Empty;

    public Character? Candidate { get; private set; }

    public IReadOnlyList<string> Options =>
        Step switch
        {
            CharacterCreationStep.Race => RaceNames,
            CharacterCreationStep.Gender => ["Male", "Female"],
            CharacterCreationStep.CharacterClass =>
                classes.Select(value => ClassNames[(int)value]).ToArray(),
            CharacterCreationStep.Deity =>
                deities.Select(value => DeityNames[value]).ToArray(),
            CharacterCreationStep.Alignment =>
                alignments.Select(value => AlignmentNames[value]).ToArray(),
            _ => [],
        };

    public string Title =>
        Step switch
        {
            CharacterCreationStep.Race => "Pick Race",
            CharacterCreationStep.Gender => "Pick Gender",
            CharacterCreationStep.CharacterClass => "Pick Class",
            CharacterCreationStep.Deity => "Pick God",
            CharacterCreationStep.Alignment => "Pick Alignment",
            CharacterCreationStep.Name => "Enter Character Name",
            CharacterCreationStep.Confirm => "Confirm Character",
            _ => throw new InvalidOperationException(
                $"Unknown creation step {Step}."),
        };

    public void MoveSelection(int amount)
    {
        var count = Options.Count;
        if (count == 0)
        {
            return;
        }

        Selection = (Selection + amount % count + count) % count;
        Status = string.Empty;
    }

    public void Type(char character)
    {
        if (Step != CharacterCreationStep.Name ||
            Name.Length >= 15 ||
            character > '\u00ff' ||
            char.IsControl(character))
        {
            return;
        }

        Name += character;
        Status = string.Empty;
    }

    public void Backspace()
    {
        if (Step != CharacterCreationStep.Name || Name.Length == 0)
        {
            return;
        }

        Name = Name[..^1];
        Status = string.Empty;
    }

    public bool Submit()
    {
        Status = string.Empty;
        switch (Step)
        {
            case CharacterCreationStep.Race:
                race = Races[Selection];
                classes = CharacterRaceClassRules.For(race);
                Advance(CharacterCreationStep.Gender);
                return true;
            case CharacterCreationStep.Gender:
                gender = (sbyte)Selection;
                Advance(CharacterCreationStep.CharacterClass);
                return true;
            case CharacterCreationStep.CharacterClass:
                characterClass = classes[Selection];
                if (IsCleric(characterClass))
                {
                    deities = race is Race.MountainDwarf or Race.HillDwarf
                        ? [6]
                        : [1, 2, 3, 4, 5, 6, 7];
                    Advance(CharacterCreationStep.Deity);
                }
                else
                {
                    deity = 0;
                    alignments = CharacterCreationAlignmentRules.For(
                        characterClass,
                        deity);
                    Advance(CharacterCreationStep.Alignment);
                }
                return true;
            case CharacterCreationStep.Deity:
                deity = deities[Selection];
                alignments = CharacterCreationAlignmentRules.For(
                    characterClass,
                    deity);
                Advance(CharacterCreationStep.Alignment);
                return true;
            case CharacterCreationStep.Alignment:
                alignment = alignments[Selection];
                Advance(CharacterCreationStep.Name);
                return true;
            case CharacterCreationStep.Name:
                if (!IsValidName(Name))
                {
                    Status =
                        "Enter 1-15 Latin-1 characters with a valid file name.";
                    return false;
                }
                Candidate = creation.Create(
                    new(
                        id,
                        Name,
                        race,
                        characterClass,
                        gender,
                        deity,
                        alignment,
                        characterClass == CharacterClass.Knight
                            ? new ItemId(1)
                            : null),
                    random);
                Advance(CharacterCreationStep.Confirm);
                return true;
            case CharacterCreationStep.Confirm:
                return Candidate is not null;
            default:
                throw new InvalidOperationException(
                    $"Unknown creation step {Step}.");
        }
    }

    public void Reroll()
    {
        if (Step != CharacterCreationStep.Confirm || Candidate is null)
        {
            return;
        }

        creation.Reroll(Candidate, random);
        Status = "Abilities rerolled.";
    }

    public static bool IsValidName(string value) =>
        value.Length is >= 1 and <= 15 &&
        value.All(character =>
            character <= '\u00ff' &&
            !char.IsControl(character)) &&
        SaveFileStem(value).Length > 0;

    public static string SaveFileStem(string value) =>
        new string(
            value.Where(character =>
                char.IsAsciiLetterOrDigit(character) ||
                character is '-' or '_')
            .Take(8)
            .ToArray())
            .ToUpperInvariant();

    private static bool IsCleric(CharacterClass characterClass) =>
        characterClass is
            CharacterClass.Cleric or
            CharacterClass.ClericFighter or
            CharacterClass.ClericFighterMage or
            CharacterClass.ClericRanger or
            CharacterClass.ClericMage or
            CharacterClass.ClericThief;

    private void Advance(CharacterCreationStep step)
    {
        Step = step;
        Selection = 0;
        Status = string.Empty;
    }
}
