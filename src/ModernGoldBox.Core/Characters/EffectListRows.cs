namespace ModernGoldBox.Core.Characters;

/// <summary>
/// The camp's Display list (camp.pas:CampDisplayMenu, CoK 607-704, DKK 572-667): each member's name, the effects the game shows for it, and a
/// blank line. Each game names its own effects.
/// </summary>
// DECIDED (user, 2026-12-24, compare/camp.md CA-10): DKK's list in both games: the blank first row and the blank lines between members are
// headings, so the highlight passes over them (CoK camp.pas:639-640 and 694 make them plain rows).
public static class EffectListRows
{
    public const string NoEffects = " <No Spell Effects>";

    /// <summary>
    /// The name the list shows for an effect: for one a spell leaves, the first spell that leaves it, or "Funky--id" when
    /// none does; else its fixed label, or null for an effect the list does not show.
    /// </summary>
    /// <param name="spellEffects">The effects named by their spell.</param>
    /// <param name="spellCount">The spells are numbered from 1 to this.</param>
    /// <param name="effectOf">The effect a spell leaves, 0 for none.</param>
    public static string? NameOf(
        byte effect, IReadOnlySet<byte> spellEffects, IReadOnlyDictionary<byte, string> labels, int spellCount,
        Func<int, int> effectOf, Func<int, string> spellName)
    {
        ArgumentNullException.ThrowIfNull(spellEffects);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(effectOf);
        ArgumentNullException.ThrowIfNull(spellName);
        if (!spellEffects.Contains(effect))
        {
            return labels.GetValueOrDefault(effect);
        }
        for (var spell = 1; spell <= spellCount; spell++)
        {
            if (effectOf(spell) == effect)
            {
                return spellName(spell);
            }
        }
        return "Funky--" + effect;
    }

    /// <param name="party">The members in list order.</param>
    /// <param name="name">A member's name.</param>
    /// <param name="effects">The names of a member's effects in order, null for one the list does not show.</param>
    public static List<(string Text, bool Heading)> Build<T>(
        IEnumerable<T> party, Func<T, string> name, Func<T, IEnumerable<string?>> effects)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(effects);
        var rows = new List<(string, bool)> { (" ", true) };
        foreach (var member in party)
        {
            rows.Add((name(member), true));
            var count = rows.Count;
            rows.AddRange(effects(member).OfType<string>().Select(effect => (" " + effect, false)));
            if (rows.Count == count)
            {
                rows.Add((NoEffects, false));
            }

            rows.Add((" ", true));
        }

        return rows;
    }
}
