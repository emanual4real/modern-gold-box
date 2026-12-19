using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The spell the training flow asks a new spell level for:
/// chargen.pas:1811-1816 repeats viewchar.pas:SpellMenu(4, 4, ...) until a
/// spell is chosen or the list is empty. The list is
/// magic.pas:GenerateSpellList(4) (lines 749-760), drawn by
/// SpellMenu (lines 1137-1146) and answered by
/// magic.pas:SpellSelection(4) (lines 489-540) through
/// menucore.pas:MenuVertical (lines 640-731).
/// </summary>
public sealed class LevelUpSpellMenuSession
{
    /// <summary>SpellSelection's window: rows 5-22 (line 523).</summary>
    public const int Rows = 18;

    /// <summary>SpellSelection's prompt for selection types 1-4 (line 513).</summary>
    public const string Query = "Choose Spell: ";

    /// <summary>SpellMenu's row-1 text after the name (line 1146): 'Spells ' + 'to Choose'.</summary>
    public const string Title = "Spells to Choose";

    private readonly LabeledVerticalMenu menu;
    private readonly IReadOnlyList<SpellId> spells;
    private readonly SharedHorizontalChoice highlight = new();

    private LevelUpSpellMenuSession(
        Character character,
        IReadOnlyList<SpellMenuRow> rows)
    {
        Character = character;
        spells = rows
            .Where(row => !row.IsHeader)
            .Select(row => row.Entry!.Spell)
            .ToArray();
        // SpellSelection (lines 509-518): selection type 4 is titled
        // 'Learn' and, unlike the others, adds no Exit.
        menu = new LabeledVerticalMenu(
            rows.Select(SpellMenuMembers.From).ToArray(),
            Rows,
            commands: "Learn",
            addExit: false);
        Commands = NewCommands();
    }

    public Character Character { get; }

    /// <summary>The list, its highlight and its page.</summary>
    public LabeledVerticalMenu Menu => menu;

    /// <summary>The row-24 menu: Learn, then Next and Prev as pages allow.</summary>
    public HorizontalMenuSession Commands { get; private set; }

    /// <summary>
    /// The spell under the highlight, as SpellSelection counts it
    /// (lines 524-531): the non-label members before it.
    /// </summary>
    public SpellId HighlightedSpell
    {
        get
        {
            var index = 0;
            for (var member = 0; member < menu.Selection; member++)
            {
                if (!menu.Members[member].IsLabel)
                {
                    index++;
                }
            }
            return spells[index];
        }
    }

    /// <summary>
    /// The session for a character, or null when the list is empty
    /// (GenerateSpellList returns False, line 1149).
    /// </summary>
    public static LevelUpSpellMenuSession? Begin(
        Character character,
        SpellMenuListBuilder? builder = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        var rows = (builder ?? new SpellMenuListBuilder())
            .Build(character, SpellMenuMode.Learn, inCombat: false)
            .Rows ?? [];
        return rows.Count == 0
            ? null
            : new LevelUpSpellMenuSession(character, rows);
    }

    /// <summary>
    /// One key through MenuVertical's bottom-row menu and its own
    /// dispatch (lines 696-731). Returns the spell chosen, or null while
    /// the menu stays up.
    /// </summary>
    /// <remarks>
    /// Escape ends MenuVertical with NONE (line 710), SpellSelection
    /// returns 0 and chargen.pas:1813-1814 opens the menu again, so the
    /// player cannot leave without a spell. The reopened menu starts on
    /// the first command, as every MenuVertical call does (line 658).
    /// Unimplemented: the mouse branch of Enter (menucore.pas:716-728).
    /// </remarks>
    public SpellId? HandleKey(MenuKey key)
    {
        var answer = MenuHorizontalInput.Route(
            Commands,
            key,
            reinterpret: true);
        highlight.Value = Commands.Selection;
        if (answer is not { } ended)
        {
            return null;
        }

        if (ended.Extended)
        {
            switch ((byte)ended.Choice)
            {
                case MenuScanCode.Up:
                    menu.MoveLine(down: false);
                    break;
                case MenuScanCode.Down:
                    menu.MoveLine(down: true);
                    break;
                case MenuScanCode.PageUp when menu.HasPreviousPage:
                    menu.MovePage(down: false);
                    break;
                case MenuScanCode.PageDown when menu.HasNextPage:
                    menu.MovePage(down: true);
                    break;
            }
            RebuildCommands();
            return null;
        }

        switch (ended.Choice)
        {
            case 'P':
                menu.MovePage(down: false);
                RebuildCommands();
                return null;
            case 'N':
                menu.MovePage(down: true);
                RebuildCommands();
                return null;
            case '\0':
                // Escape: SpellSelection's result is 0 and chargen asks again.
                highlight.Value = 0;
                Commands.Select(0);
                return null;
            case 'L':
                return HighlightedSpell;
            default:
                // Space and any other answer: SpellSelection's loop
                // (lines 519-521) runs MenuVertical again.
                return null;
        }
    }

    private HorizontalMenuSession NewCommands()
    {
        var commands = new HorizontalMenuSession(menu.CommandText);
        commands.Select(highlight.ClampTo(commands.Options.Count));
        return commands;
    }

    /// <summary>
    /// The command row is rebuilt each pass with the shared highlight
    /// kept unless it is past the new options (menucore.pas:209-210).
    /// </summary>
    private void RebuildCommands() => Commands = NewCommands();
}
