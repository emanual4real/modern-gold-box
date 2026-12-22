using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellMenuListBuilder
{
    public const int ScrollPointerLimit = 49;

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
        bool inCombat,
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
                        spell,
                        inCombat))
                    .Select(spell => new SpellMenuEntry(spell))
                    .ToList(),
            SpellMenuMode.KnownNotMemorized =>
                KnownSpellDefinitions.All
                    .Where(definition =>
                        character.Spells.Known[definition.Id.ChampionsNumber - 1] &&
                        MagicSpellRules.ClassCanCastSpell(
                            character,
                            definition.Id,
                            inCombat) &&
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
                        spell,
                        inCombat))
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
        if (scrollMode && entries.Count > ScrollPointerLimit)
        {
            throw new InvalidOperationException(
                $"The spell menu supports at most {ScrollPointerLimit} scroll entries.");
        }

        List<byte>? counts = null;
        var orderedEntries = scrollMode
            ? entries
            : InsertNonScrollEntries(entries, out counts);
        var ordered = orderedEntries
            .Select(entry => entry.Spell)
            .Distinct()
            .ToList();
        counts ??= ordered.Select(_ => (byte)1).ToList();
        var levels = new List<byte>();
        var rows = new List<SpellMenuRow>();
        byte? lastLevel = null;
        var spellIndex = 0;
        foreach (var entry in orderedEntries)
        {
            var level = KnownSpellDefinitions.All[
                entry.Spell.ChampionsNumber - 1].Level;
            if (lastLevel != level)
            {
                levels.Add(level);
                rows.Add(SpellMenuRow.Header(level));
                lastLevel = level;
            }

            rows.Add(SpellMenuRow.Spell(
                entry,
                scrollMode ? (byte)1 : counts[spellIndex++]));
        }

        return new(ordered, levels, orderedEntries, counts, rows);
    }

    private static List<SpellMenuEntry> InsertNonScrollEntries(
        IReadOnlyList<SpellMenuEntry> entries,
        out List<byte> counts)
    {
        var ordered = new List<SpellMenuEntry>();
        counts = [];
        foreach (var entry in entries)
        {
            var existing = ordered.FindIndex(
                candidate => candidate.Spell == entry.Spell);
            if (existing >= 0)
            {
                counts[existing] = checked(
                    (byte)(counts[existing] + 1));
                continue;
            }

            var level = KnownSpellDefinitions.All[
                entry.Spell.ChampionsNumber - 1].Level;
            var insertion = ordered.FindIndex(candidate =>
                KnownSpellDefinitions.All[candidate.Spell.ChampionsNumber - 1].Level >
                level);
            if (insertion < 0)
            {
                insertion = ordered.Count;
            }

            ordered.Insert(insertion, entry);
            counts.Insert(insertion, 1);
        }

        return ordered;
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
            if (entry.Spell.ChampionsNumber != 0 &&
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
