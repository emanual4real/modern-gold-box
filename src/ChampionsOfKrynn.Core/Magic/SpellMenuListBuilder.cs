using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellMenuListBuilder
{
    private readonly LevelUpSpellService levelUp;
    private readonly ScrollIdentificationService scrolls;

    public SpellMenuListBuilder(
        LevelUpSpellService? levelUp = null,
        BaseItemCatalog? baseItems = null)
    {
        this.levelUp = levelUp ?? new();
        scrolls = new(baseItems);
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
                        !MagicSpellRules.SpellKnown(
                            character,
                            definition.Id))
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
                BuildCurrentScroll(character, scrolls),
            SpellMenuMode.AllScrolls =>
                BuildAllScrolls(character, scrolls),
            SpellMenuMode.PendingScribing =>
                BuildPendingScribing(character, scrolls),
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
        Character character,
        ScrollIdentificationService scrolls)
    {
        var item = character.Inventory.FirstOrDefault(
            ScrollCastingRules.IsReadable);
        return item?.Variant is not ScrollData scroll ||
            !scrolls.CanRead(character, item)
            ? []
            : ReadScroll(scroll);
    }

    private static IReadOnlyList<SpellId> BuildAllScrolls(
        Character character,
        ScrollIdentificationService scrolls) =>
        character.Inventory
            .Where(ScrollCastingRules.IsReadable)
            .Where(item =>
                ScrollCastingRules.MatchesRobeOrder(character, item))
            .Where(item => scrolls.CanRead(character, item))
            .Select(item => item.Variant)
            .Cast<ScrollData>()
            .SelectMany(ReadScroll)
            .Distinct()
            .ToList();

    private static IReadOnlyList<SpellId> BuildPendingScribing(
        Character character,
        ScrollIdentificationService scrolls) =>
        character.Inventory
            .Where(ScrollCastingRules.IsReadable)
            .Where(item =>
                ScrollCastingRules.MatchesRobeOrder(character, item))
            .Where(item => scrolls.CanRead(character, item))
            .Select(item => item.Variant)
            .Cast<ScrollData>()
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
