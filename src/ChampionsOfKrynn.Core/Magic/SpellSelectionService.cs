namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellSelectionService
{
    public SpellSelectionMenu CreateMenu(
        SpellSelectionMode mode,
        int index,
        bool bonusFlag = false)
    {
        var (prompt, title) = mode switch
        {
            SpellSelectionMode.Display => ("", ""),
            SpellSelectionMode.Cast => ("Choose Spell: ", "Cast"),
            SpellSelectionMode.Memorize => ("Choose Spell: ", "Memorize"),
            SpellSelectionMode.Scribe => ("Choose Spell: ", "Scribe"),
            SpellSelectionMode.Learn => ("Choose Spell: ", "Learn"),
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        var redraw = mode == SpellSelectionMode.Cast ||
                     mode == SpellSelectionMode.Learn ||
                     mode == SpellSelectionMode.Memorize && bonusFlag ||
                     index < 0;

        return new(
            mode,
            prompt,
            title,
            mode == SpellSelectionMode.Memorize ? (byte)15 : (byte)22,
            mode != SpellSelectionMode.Learn,
            redraw,
            index < 0 ? 0 : index);
    }

    public SpellSelectionResult Resolve(
        SpellMenuSelection selection,
        SpellSelectionMode mode,
        int index,
        SpellSelectionKey key)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (!IsCompletionKey(key))
        {
            throw new ArgumentOutOfRangeException(
                nameof(key),
                "The key does not complete spell selection.");
        }

        var entries = selection.Entries;
        var selectableCount = mode == SpellSelectionMode.Scribe &&
                              entries is not null
            ? entries.Count
            : selection.Spells.Count;
        if (selectableCount == 0 ||
            index < 0 ||
            index >= selectableCount)
        {
            return new(key, index, null);
        }

        var entry = mode == SpellSelectionMode.Scribe && entries is not null
            ? entries[index]
            : null;
        var spell = key is SpellSelectionKey.None or SpellSelectionKey.Exit
            ? (SpellId?)null
            : entry?.Spell ?? selection.Spells[index];
        return new(key, index, spell, entry);
    }

    public SpellId? Select(
        SpellMenuSelection selection,
        int index)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.Spells.Count == 0)
        {
            return null;
        }

        if (index < 0 ||
            index >= selection.Spells.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                "The selected spell index is outside the menu.");
        }

        return selection.Spells[index];
    }

    public SpellId? SelectById(
        SpellMenuSelection selection,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return selection.Spells.Contains(spell)
            ? spell
            : null;
    }

    public SpellMenuEntry? SelectEntry(
        SpellMenuSelection selection,
        int index)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var entries = selection.Entries ??
            throw new InvalidOperationException(
                "The menu selection has no source-aware entries.");
        return SelectCore(entries, index);
    }

    public static bool IsCompletionKey(SpellSelectionKey key) =>
        key is SpellSelectionKey.None or
            SpellSelectionKey.Enter or
            SpellSelectionKey.Cast or
            SpellSelectionKey.Exit or
            SpellSelectionKey.Learn or
            SpellSelectionKey.Memorize or
            SpellSelectionKey.Scribe;

    private static T SelectCore<T>(
        IReadOnlyList<T> entries,
        int index)
    {
        if (index < 0 || index >= entries.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                "The selected spell index is outside the menu.");
        }

        return entries[index];
    }
}
