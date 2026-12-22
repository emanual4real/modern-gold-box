using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampMemorizeCommand
{
    private readonly IReadOnlyDictionary<SpellId, SpellDefinition> definitions;
    private readonly SpellSlotCalculator slots;

    public CampMemorizeCommand(IEnumerable<SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var materialized = definitions.ToArray();
        this.definitions = materialized.ToDictionary(definition => definition.Id);
        slots = new(materialized);
    }

    public CampMemorizeResult Execute(Character character, SpellId spellId, bool useMagicUserBonus = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!definitions.TryGetValue(spellId, out var definition))
        {
            return CampMemorizeResult.Failure($"Unknown spell ID {spellId.ChampionsNumber}.");
        }

        if (definition.CastClass == 2)
        {
            if (definition.Level != 0)
            {
                return CampMemorizeResult.Failure("Invalid special-spell definition.");
            }
        }
        else if (definition.CastClass >= 4 || definition.Level is < 1 or > 5)
        {
            return CampMemorizeResult.Failure("That spell cannot be memorized in camp.");
        }

        var availability = slots.Calculate(character, definition.Level, definition.CastClass);
        var canUseBonus = definition.CastClass == 3 && useMagicUserBonus;
        if (availability.Remaining == 0 && !canUseBonus)
        {
            return CampMemorizeResult.Failure("No spell slot remains for that class and level.");
        }

        var emptySlot = -1;
        for (var index = 0; index < character.Spells.Memorized.Count; index++)
        {
            if (character.Spells.Memorized[index] is null)
            {
                emptySlot = index;
                break;
            }
        }

        if (emptySlot < 0)
        {
            return CampMemorizeResult.Failure("All memorized-spell slots are occupied.");
        }

        character.Spells.SetMemorized(emptySlot, spellId, true);
        character.Spells.SortMemorized();
        return CampMemorizeResult.Success();
    }
}
