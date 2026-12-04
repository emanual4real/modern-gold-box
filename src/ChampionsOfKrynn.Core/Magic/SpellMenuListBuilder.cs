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
        SpellMenuMode mode,
        Item? currentScroll = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var entries = mode switch
        {
            SpellMenuMode.Memorized =>
                character.Spells.Memorized
                    .Where(slot => slot is { Pending: false })
                    .Select(slot => slot!.Spell)
                    .Where(spell => MagicSpellRules.ClassCanCastSpell(
                        character,
                        spell))
                    .Select(spell => new SpellMenuEntry(spell))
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
                    .Select(spell => new SpellMenuEntry(spell))
                    .ToList(),
            SpellMenuMode.PendingMemorization =>
                character.Spells.Memorized
                    .Where(slot => slot is { Pending: true })
                    .Select(slot => slot!.Spell)
                    .Where(spell => MagicSpellRules.ClassCanCastSpell(
                        character,
                        spell))
                    .Select(spell => new SpellMenuEntry(spell, Pending: true))
                    .ToList(),
            SpellMenuMode.Learn =>
                levelUp.GetAvailableSpells(character)
                    .Select(spell => new SpellMenuEntry(spell))
                    .ToList(),
            SpellMenuMode.CurrentScroll =>
                BuildCurrentScroll(character, currentScroll, scrolls),
            SpellMenuMode.AllScrolls =>
                BuildAllScrolls(character, scrolls),
            SpellMenuMode.PendingScribing =>
                BuildPendingScribing(character, scrolls),
            _ => throw new ArgumentOutOfRangeException(
                nameof(mode)),
        };

        var scrollMode = mode is
            SpellMenuMode.CurrentScroll or
            SpellMenuMode.AllScrolls or
            SpellMenuMode.PendingScribing;
        var orderedEntries = scrollMode
            ? entries
            : entries
                .OrderBy(entry => KnownSpellDefinitions.All[
                    entry.Spell.Value - 1].Level)
                .ToList();
        var ordered = orderedEntries
            .Select(entry => entry.Spell)
            .Distinct()
            .ToList();
        var counts = ordered
            .Select(spell => scrollMode
                ? (byte)1
                : checked((byte)orderedEntries.Count(
                    entry => entry.Spell == spell)))
            .ToList();
        var levels = new List<byte>();
        foreach (var entry in orderedEntries)
        {
            var level = KnownSpellDefinitions.All[
                entry.Spell.Value - 1].Level;
            if (levels.Count == 0 ||
                levels[^1] != level)
            {
                levels.Add(level);
            }
        }

        return new(ordered, levels, orderedEntries, counts);
    }

    private static IReadOnlyList<SpellMenuEntry> BuildCurrentScroll(
        Character character,
        Item? currentScroll,
        ScrollIdentificationService scrolls)
    {
        return currentScroll is null ||
            !character.Inventory.Contains(currentScroll) ||
            !ScrollCastingRules.IsReadable(currentScroll) ||
            !scrolls.CanRead(character, currentScroll)
            ? []
            : ReadScroll(currentScroll);
    }

    private static IReadOnlyList<SpellMenuEntry> BuildAllScrolls(
        Character character,
        ScrollIdentificationService scrolls) =>
        character.Inventory
            .Where(ScrollCastingRules.IsReadable)
            .Where(item =>
                ScrollCastingRules.MatchesRobeOrder(character, item))
            .Where(item => scrolls.CanRead(character, item))
            .SelectMany(item => ReadScroll(item))
            .ToList();

    private static IReadOnlyList<SpellMenuEntry> BuildPendingScribing(
        Character character,
        ScrollIdentificationService scrolls) =>
        character.Inventory
            .Where(ScrollCastingRules.IsReadable)
            .Where(item =>
                ScrollCastingRules.MatchesRobeOrder(character, item))
            .Where(item => scrolls.CanRead(character, item))
            .SelectMany(item => ReadScroll(item, pendingOnly: true))
            .ToList();

    private static IReadOnlyList<SpellMenuEntry> ReadScroll(
        Item item,
        bool pendingOnly = false)
    {
        var scroll = (ScrollData)item.Variant;
        var entries = new[] { scroll.First, scroll.Second, scroll.Third };
        var result = new List<SpellMenuEntry>();
        for (byte slot = 0; slot < entries.Length; slot++)
        {
            var entry = entries[slot];
            if (entry.Spell.Value != 0 &&
                (!pendingOnly || entry.Pending))
            {
                result.Add(new(
                    entry.Spell,
                    item,
                    slot,
                    entry.Pending));
            }
        }

        return result;
    }
}
