using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>One row of the spell menu (types.pas TMenuRow, less its link): a level heading or a spell's line.</summary>
public sealed record SpellListRow(string Name, bool Heading);

/// <summary>
/// The spell list magic.pas builds for SpellSelection: GDVars.spellListHead (the rows), entrySpellIds (the spell of each non-heading
/// row), entryCopies (how many of it) and entryScrolls (the scroll each line was read from). <see cref="Insert"/> is
/// InsertSpellEntry (sorted by level, repeats counted), <see cref="AddScrollLine"/> is AddScrollSpellLine (in scroll order) and
/// <see cref="AddHeadings"/> is the grouping step at the end of GenerateSpellList.
/// </summary>
public sealed class SpellList
{
    private const string Star = " *";
    private const string Blank = "  ";
    private const int EntryCount = 74;

    /// <summary>The rows, first to last.</summary>
    public List<SpellListRow> Rows { get; } = [];

    /// <summary>entrySpellIds[0..73]: the spell (bit 7 clear) of each spell row, 0 past the last.</summary>
    public byte[] EntrySpellIds { get; } = new byte[EntryCount];

    /// <summary>entryCopies[0..73]: the count Insert keeps for each entry.</summary>
    public byte[] EntryCopies { get; } = new byte[EntryCount];

    /// <summary>entryScrolls: the index in the character's items of the scroll each scroll line came from, in line order.</summary>
    public List<int> EntryScrolls { get; } = [];

    private static sbyte Level(byte spell) => SpellTable.Get((byte)(spell & 0x7F))?.Level ?? 0;

    private static string Label(byte spell, bool marked) => (marked ? Star : Blank) + SpellNames.Get((byte)(spell & 0x7F));

    /// <summary>
    /// magic.pas:InsertSpellEntry (658-): puts a spell into the list after the others of its level (or at the end of a lower level's
    /// run), a repeat of a spell already there counting up its row's (N); bit 7 of the id marks the spell with a star.
    /// </summary>
    // A marked and an unmarked copy of one spell share a row, which takes its star from the copy inserted last (magic.pas:710-713).
    public void Insert(byte spellId)
    {
        var spell = (byte)(spellId & 0x7F);
        var kind = Level(spellId);
        var position = 0;
        int node;
        if (Rows.Count == 0)
        {
            Array.Clear(EntryCopies);
            Rows.Add(new SpellListRow("", false));
            node = 0;
            EntryCopies[position] = 1;
        }
        else
        {
            node = 0;
            var found = false;
            while (node < Rows.Count && !found)
            {
                if (!Rows[node].Heading)
                {
                    if (Level(EntrySpellIds[position]) <= kind && EntrySpellIds[position] != spell)
                    {
                        position++;
                        node++;
                    }
                    else
                    {
                        found = true;
                    }
                }
                else
                {
                    node++;
                    position++;
                }
            }

            if (EntrySpellIds[position] != spell)
            {
                Rows.Insert(node, new SpellListRow("", false));
                var saved = (byte)1;
                for (var index = position; index < EntryCount; index++)
                {
                    (EntryCopies[index], saved) = (saved, EntryCopies[index]);
                }
            }
            else
            {
                EntryCopies[position]++;
            }
        }

        var name = Label(spellId, spellId > 0x7F);
        if (EntryCopies[position] > 1)
        {
            name += " (" + EntryCopies[position] + ")";
        }

        Rows[node] = new SpellListRow(name, false);
        if (EntrySpellIds[position] != spell)
        {
            var saved = EntrySpellIds[position];
            EntrySpellIds[position] = spell;
            for (var index = position + 1; index < EntryCount; index++)
            {
                (EntrySpellIds[index], saved) = (saved, EntrySpellIds[index]);
            }
        }
    }

    /// <summary>
    /// magic.pas:AddScrollSpellLine (618-): appends a spell's line, behind a level heading when its level differs from the last
    /// spell's (the first spell is compared with level 0), and notes the spell in entrySpellIds.
    /// </summary>
    public void AddScrollLine(byte spellId)
    {
        var count = 0;
        byte previous = 0;
        if (Rows.Count > 0)
        {
            count = 1;
            for (var node = 0; node < Rows.Count - 1; node++)
            {
                if (!Rows[node].Heading)
                {
                    count++;
                }
            }

            previous = (byte)Level(EntrySpellIds[count - 1]);
        }

        if ((byte)Level(spellId) != previous)
        {
            Rows.Add(new SpellListRow(SpellNames.LevelLabels[Level(spellId)], true));
        }

        Rows.Add(new SpellListRow(Label(spellId, spellId > 0x7F), false));
        EntrySpellIds[count] = (byte)(spellId & 0x7F);
    }

    /// <summary>
    /// The grouping step of magic.pas:GenerateSpellList (836-): a level heading in front of each run of spells of one level, the first
    /// at the head of the list.
    /// </summary>
    public void AddHeadings()
    {
        if (Rows.Count == 0)
        {
            return;
        }

        var index = 0;
        var kind = Level(EntrySpellIds[index]);
        Rows.Insert(0, new SpellListRow(SpellNames.LevelLabels[kind], true));
        var current = 0;
        do
        {
            var saved = kind;
            if (EntrySpellIds[index] != 0)
            {
                kind = Level(EntrySpellIds[index]);
            }

            if (saved < kind)
            {
                Rows.Insert(current + 1, new SpellListRow(SpellNames.LevelLabels[kind], true));
                current++;
            }

            index++;
            current++;
        }
        while (current < Rows.Count);
    }
}
