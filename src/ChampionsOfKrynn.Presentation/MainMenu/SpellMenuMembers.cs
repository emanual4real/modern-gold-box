using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The list lines magic.pas:AddSpellToList (lines 655-660) gives
/// MenuVertical: a level heading is a label, a spell is two spaces
/// (" *" for one being memorized), its name and " (n)" for a repeat.
/// </summary>
public static class SpellMenuMembers
{
    public static (string Text, bool IsLabel) From(SpellMenuRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.IsHeader)
        {
            return (row.LevelName, true);
        }
        var entry = row.Entry!;
        var text = (entry.Pending ? " *" : "  ") +
            (KnownSpellNames.Get(entry.Spell) ?? string.Empty);
        if (row.Count > 1)
        {
            text += $" ({row.Count})";
        }
        return (text, false);
    }
}
