using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class ConsoleCharacterModification
{
    private readonly Func<BaseItemCatalog>? loadCatalog;

    public ConsoleCharacterModification(
        Func<BaseItemCatalog>? loadCatalog = null)
    {
        this.loadCatalog = loadCatalog;
    }

    public void Run(Character character, TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        BaseItemCatalog? catalog = null;
        if (loadCatalog is not null)
        {
            try
            {
                catalog = loadCatalog();
            }
            catch (Exception exception) when (
                exception is IOException or InvalidDataException or
                UnauthorizedAccessException or ArgumentException)
            {
                output.WriteLine(
                    $"Could not load item definitions for recalculation: " +
                    exception.Message);
            }
        }

        var service = new CharacterModificationService(
            baseItems: catalog);
        if (!service.CanModify(character))
        {
            output.WriteLine($"{character.Identity.Name} can't be modified.");
            return;
        }

        var snapshot = service.Capture(character);
        while (true)
        {
            output.WriteLine($"Modify {character.Identity.Name}:");
            foreach (var ability in Enum.GetValues<Ability>())
            {
                var exceptional = ability == Ability.Strength && character.Progression.ExceptionalStrength > 0
                    ? $" ({character.Progression.ExceptionalStrength})"
                    : string.Empty;
                output.WriteLine($"  {(int)ability + 1}. {ability}: {character.Abilities[ability].Current}{exceptional}");
            }
            output.WriteLine($"  7. Maximum hit points: {character.MaximumHitPoints}");
            output.WriteLine($"  8. Name: {character.Identity.Name}");
            output.Write("Choose a field, K to keep, or E to cancel: ");
            var selection = input.ReadLine()?.Trim();
            if (selection is null || selection.Equals("E", StringComparison.OrdinalIgnoreCase))
            {
                service.Cancel(character, snapshot);
                output.WriteLine("Changes canceled.");
                return;
            }
            if (selection.Equals("K", StringComparison.OrdinalIgnoreCase))
            {
                service.Finalize(character);
                output.WriteLine("Changes kept in the party. Save the game or remove the character to save them.");
                return;
            }
            if (!int.TryParse(selection, out var field) || field is < 1 or > 8)
            {
                output.WriteLine("Choose a listed field, K, or E.");
                continue;
            }
            if (field == 8)
            {
                output.Write("New name (1-15 characters, ASCII space through z), or Enter to leave unchanged: ");
                var name = input.ReadLine();
                if (name is null)
                {
                    service.Cancel(character, snapshot);
                    output.WriteLine("Changes canceled.");
                    return;
                }
                name = name.Trim();
                if (name.Length == 0) continue;
                if (name.Length > 15 || name.Any(ch => ch is < ' ' or > 'z') ||
                    ConsoleCharacterCreation.SaveFileStem(name).Length == 0)
                {
                    output.WriteLine("Invalid name; include a letter, digit, '-' or '_' and use ASCII space through z.");
                    continue;
                }
                character.Identity.Rename(name);
                continue;
            }

            output.Write("Add or subtract? (A/S, Enter to leave unchanged): ");
            var direction = input.ReadLine()?.Trim();
            if (direction is null)
            {
                service.Cancel(character, snapshot);
                output.WriteLine("Changes canceled.");
                return;
            }
            if (direction.Length == 0) continue;
            if (!direction.Equals("A", StringComparison.OrdinalIgnoreCase) &&
                !direction.Equals("S", StringComparison.OrdinalIgnoreCase))
            {
                output.WriteLine("Choose A or S.");
                continue;
            }
            var increase = direction.Equals("A", StringComparison.OrdinalIgnoreCase);
            if (field == 7)
                service.SetMaximumHitPoints(character, character.MaximumHitPoints + (increase ? 1 : -1));
            else
                service.AdjustAbility(character, (Ability)(field - 1), increase);
        }
    }
}
