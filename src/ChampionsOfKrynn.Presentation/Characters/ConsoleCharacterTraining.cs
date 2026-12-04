using ChampionsOfKrynn.Core.Characters;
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

    public ConsoleCharacterTraining(
        CharacterTrainingService? training = null)
    {
        this.training = training ?? new();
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
            output.WriteLine(
                $"{character.Identity.Name} may learn a new spell, " +
                "but spell selection is not yet available.");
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
