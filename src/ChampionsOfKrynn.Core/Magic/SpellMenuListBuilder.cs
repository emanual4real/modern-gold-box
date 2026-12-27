using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Magic;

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

        var lines = scrollMode
            ? SpellListLines.InOrder(entries, Level)
            : SpellListLines.Grouped(entries, entry => entry.Spell.ChampionsNumber, Level);
        var spellLines = lines.Where(line => !line.IsHeading).ToList();
        var orderedEntries = spellLines.Select(line => line.Entry!).ToList();
        var ordered = orderedEntries
            .Select(entry => entry.Spell)
            .Distinct()
            .ToList();
        var counts = scrollMode
            ? ordered.Select(_ => (byte)1).ToList()
            : spellLines.Select(line => line.Count).ToList();
        var levels = lines
            .Where(line => line.IsHeading)
            .Select(line => line.Level)
            .ToList();
        var rows = lines
            .Select(line => line.IsHeading
                ? SpellMenuRow.Header(line.Level)
                : SpellMenuRow.Spell(line.Entry!, line.Count))
            .ToList();

        return new(ordered, levels, orderedEntries, counts, rows);
    }

    private static byte Level(SpellMenuEntry entry) =>
        KnownSpellDefinitions.All[entry.Spell.ChampionsNumber - 1].Level;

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
