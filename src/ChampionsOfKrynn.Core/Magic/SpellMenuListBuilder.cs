using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellMenuListBuilder
{
    private readonly LevelUpSpellService levelUp;

    public SpellMenuListBuilder(
        LevelUpSpellService? levelUp = null)
    {
        this.levelUp = levelUp ?? new();
    }

    public SpellMenuSelection Build(
        Character character,
        SpellMenuMode mode)
    {
        ArgumentNullException.ThrowIfNull(character);
        var spells = mode switch
        {
            SpellMenuMode.Memorized =>
                character.Spells.Memorized
                    .Where(slot => slot is { Pending: false })
                    .Select(slot => slot!.Spell)
                    .Where(spell => MagicSpellRules.ClassCanCastSpell(
                        character,
                        spell))
                    .ToList(),
            SpellMenuMode.KnownNotMemorized =>
                KnownSpellDefinitions.All
                    .Where(definition =>
                        character.Spells.Known[definition.Id.Value - 1] &&
                        MagicSpellRules.ClassCanCastSpell(
                            character,
                            definition.Id) &&
                        !character.Spells.Memorized
                            .Any(slot => slot is { Pending: false } &&
                                         slot.Spell == definition.Id))
                    .Select(definition => definition.Id)
                    .ToList(),
            SpellMenuMode.PendingMemorization =>
                character.Spells.Memorized
                    .Where(slot => slot is { Pending: true })
                    .Select(slot => slot!.Spell)
                    .Where(spell => MagicSpellRules.ClassCanCastSpell(
                        character,
                        spell))
                    .ToList(),
            SpellMenuMode.Learn =>
                levelUp.GetAvailableSpells(character).ToList(),
            SpellMenuMode.CurrentScroll =>
                BuildCurrentScroll(character),
            SpellMenuMode.AllScrolls =>
                BuildAllScrolls(character),
            SpellMenuMode.PendingScribing =>
                BuildPendingScribing(character),
            _ => throw new ArgumentOutOfRangeException(
                nameof(mode)),
        };

        var ordered = spells
            .Distinct()
            .OrderBy(spell => KnownSpellDefinitions.All[
                spell.Value - 1].Level)
            .ThenBy(spell => spell.Value)
            .ToList();
        var levels = ordered
            .Select(spell => KnownSpellDefinitions.All[
                spell.Value - 1].Level)
            .Distinct()
            .ToList();
        return new(ordered, levels);
    }

    private static IReadOnlyList<SpellId> BuildCurrentScroll(
        Character character)
    {
        var scroll = character.Inventory
            .Select(item => item.Variant)
            .OfType<ScrollData>()
            .FirstOrDefault();
        return scroll is null
            ? []
            : ReadScroll(scroll);
    }

    private static IReadOnlyList<SpellId> BuildAllScrolls(
        Character character) =>
        character.Inventory
            .Select(item => item.Variant)
            .OfType<ScrollData>()
            .SelectMany(ReadScroll)
            .Distinct()
            .ToList();

    private static IReadOnlyList<SpellId> BuildPendingScribing(
        Character character) =>
        character.Inventory
            .Select(item => item.Variant)
            .OfType<ScrollData>()
            .SelectMany(scroll =>
                new[] { scroll.First, scroll.Second, scroll.Third }
                    .Where(spell => spell.Pending)
                    .Select(spell => spell.Spell))
            .Distinct()
            .ToList();

    private static IReadOnlyList<SpellId> ReadScroll(
        ScrollData scroll) =>
        new[] { scroll.First, scroll.Second, scroll.Third }
            .Where(spell => spell.Spell.Value != 0)
            .Select(spell => spell.Spell)
            .Distinct()
            .ToList();
}
