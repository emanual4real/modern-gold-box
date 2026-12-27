using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>One row of the spell menu (types.pas TMenuRow, less its link): a level heading or a spell's line.</summary>
public sealed record SpellListRow(string Name, bool Heading);

/// <summary>
/// The spell list magic.pas builds for SpellSelection: GDVars.spellListHead (the rows), entrySpellIds (the spell of each non-heading
/// row), entryCopies (how many of it) and entryScrolls (the scroll each line was read from). <see cref="SpellListLines"/> lays the rows
/// out: <see cref="Insert"/> and <see cref="AddHeadings"/> are InsertSpellEntry and the grouping step of GenerateSpellList,
/// <see cref="AddScrollLine"/> is AddScrollSpellLine. A list takes one kind or the other.
/// </summary>
public sealed class SpellList
{
    private const string Star = " *";
    private const string Blank = "  ";
    private const int EntryCount = 74;

    private readonly List<byte> offered = [];
    private bool scrollOrder;
    private bool headed;

    /// <summary>The rows, first to last.</summary>
    public List<SpellListRow> Rows { get; } = [];

    /// <summary>entrySpellIds[0..73]: the spell (bit 7 clear) of each spell row, 0 past the last.</summary>
    public byte[] EntrySpellIds { get; } = new byte[EntryCount];

    /// <summary>entryCopies[0..73]: the count of each entry of a list sorted by level.</summary>
    public byte[] EntryCopies { get; } = new byte[EntryCount];

    /// <summary>entryScrolls: the index in the character's items of the scroll each scroll line came from, in line order.</summary>
    public List<int> EntryScrolls { get; } = [];

    private static byte Level(byte spell) => (byte)(SpellTable.Get((byte)(spell & 0x7F))?.Level ?? 0);

    /// <summary>
    /// magic.pas:InsertSpellEntry (658-): puts a spell into the list after the others of its level, a repeat of a spell already there
    /// counting up its row's (N); bit 7 of the id marks the spell with a star.
    /// </summary>
    public void Insert(byte spellId)
    {
        offered.Add(spellId);
        Rebuild();
    }

    /// <summary>magic.pas:AddScrollSpellLine (618-): appends a spell's line, behind a level heading when the level changes.</summary>
    public void AddScrollLine(byte spellId)
    {
        scrollOrder = true;
        offered.Add(spellId);
        Rebuild();
    }

    /// <summary>The grouping step of magic.pas:GenerateSpellList (836-): shows the level headings of the inserted spells.</summary>
    public void AddHeadings()
    {
        headed = true;
        Rebuild();
    }

    private void Rebuild()
    {
        var lines = scrollOrder
            ? SpellListLines.InOrder(offered, Level)
            : SpellListLines.Grouped(offered, spell => spell & 0x7F, Level);
        Rows.Clear();
        Array.Clear(EntrySpellIds);
        Array.Clear(EntryCopies);
        var entry = 0;
        foreach (var line in lines)
        {
            if (line.IsHeading)
            {
                if (scrollOrder || headed)
                {
                    Rows.Add(new SpellListRow(SpellListLines.LevelLabels[line.Level], true));
                }

                continue;
            }

            var spell = (byte)(line.Entry & 0x7F);
            var name = (line.Entry > 0x7F ? Star : Blank) + SpellNames.Get(spell);
            Rows.Add(new SpellListRow(line.Count > 1 ? name + " (" + line.Count + ")" : name, false));
            EntrySpellIds[entry] = spell;
            if (!scrollOrder)
            {
                EntryCopies[entry] = line.Count;
            }

            entry++;
        }
    }
}
