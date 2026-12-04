using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class ConsoleCharacterTraining
{
    private static readonly string[] ClassNames =
    [
        "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief",
        "Knight",
    ];

    private readonly CharacterTrainingService training;
    private readonly LevelUpSpellService levelUpSpells;

    public ConsoleCharacterTraining(
        CharacterTrainingService? training = null,
        LevelUpSpellService? levelUpSpells = null)
    {
        this.training = training ?? new();
        this.levelUpSpells = levelUpSpells ?? new();
    }

    public void Run(
        Character character,
        byte trainableClassMask,
        IRandom random,
        TextReader input,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var prepared = training.Prepare(
            character,
            trainableClassMask,
            creationMode: false,
            freeTraining: false);
        switch (prepared.Kind)
        {
            case CharacterTrainingResultKind.Unconscious:
                output.WriteLine("we only train conscious people");
                return;
            case CharacterTrainingResultKind.ClassUnavailable:
                output.WriteLine("We don't train that class here");
                return;
            case CharacterTrainingResultKind.InsufficientExperience:
                output.WriteLine("Not Enough Experience");
                return;
        }

        output.WriteLine($"{character.Identity.Name} will become:");
        var first = true;
        foreach (var classIndex in
                 CharacterTrainingService.TrainedClassIndexes(
                     character,
                     prepared.TrainedClassMask))
        {
            var level = character.Progression.ClassLevels[classIndex] + 1;
            output.WriteLine(
                $"{(first ? "    a" : "and a")} level {level} " +
                ClassNames[classIndex]);
            first = false;
        }

        if (!Confirm(input, output))
        {
            return;
        }

        output.WriteLine("Congratulations...");
        var result = training.Complete(
            character,
            prepared.TrainedClassMask,
            creationMode: false,
            random);
        if (result.SpellSelectionRequired)
        {
            LearnSpell(character, input, output);
        }
    }

    private void LearnSpell(
        Character character,
        TextReader input,
        TextWriter output)
    {
        while (true)
        {
            var available = levelUpSpells.GetAvailableSpells(character);
            if (available.Count == 0)
            {
                output.WriteLine(
                    $"{character.Identity.Name} has no new spell available to learn.");
                return;
            }

            output.WriteLine("Learn:");
            foreach (var spell in available)
            {
                var definition = KnownSpellDefinitions.All[spell.Value - 1];
                output.WriteLine(
                    $"  {spell.Value}: " +
                    (string.IsNullOrEmpty(definition.Name)
                        ? "Unnamed spell"
                        : definition.Name) +
                    $" (level {definition.Level})");
            }

            output.Write("Spell ID, or 0 to cancel: ");
            var response = input.ReadLine();
            if (response is null)
            {
                return;
            }

            if (!byte.TryParse(response.Trim(), out var value))
            {
                output.WriteLine("Enter a numeric spell ID.");
                continue;
            }

            if (value == 0)
            {
                return;
            }

            var selected = new SpellId(value);
            if (!available.Contains(selected))
            {
                output.WriteLine("Choose one of the listed spell IDs.");
                continue;
            }

            levelUpSpells.Learn(character, selected);
            return;
        }
    }

    private static bool Confirm(TextReader input, TextWriter output)
    {
        while (true)
        {
            output.Write("Do you wish to train? (y/n): ");
            var answer = input.ReadLine()?.Trim();
            if (answer is null ||
                answer.Equals("n", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            output.WriteLine("Enter y or n.");
        }
    }
}
