namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The highlight and page state of menucore.pas:MenuVertical (lines
/// 484-700) over a list whose labels (members with inUse set) are drawn
/// but never highlighted. The bottom-row command menu is
/// <see cref="CommandText"/>; the host runs it as a MenuHorizontal.
/// </summary>
public sealed class LabeledVerticalMenu
{
    private readonly LabeledVerticalMenuMember[] members;
    private readonly string commands;
    private readonly bool addExit;

    /// <param name="members">The list, labels included.</param>
    /// <param name="rows">The window's rows (lrRow - ulRow + 1).</param>
    /// <param name="commands">The menu's own command options.</param>
    /// <param name="addExit">True to offer Exit.</param>
    /// <param name="selection">The member highlighted last time (idx).</param>
    /// <param name="firstVisible">The kept page top (firstVisibleIndex).</param>
    public LabeledVerticalMenu(
        IReadOnlyList<LabeledVerticalMenuMember> members,
        int rows,
        string commands = "",
        bool addExit = true,
        int selection = 0,
        int firstVisible = 0)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(commands);
        if (members.Count == 0)
        {
            throw new ArgumentException(
                "A vertical menu needs at least one member.",
                nameof(members));
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(selection);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            selection,
            members.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(firstVisible);
        this.members = members.ToArray();
        Rows = rows;
        this.commands = commands;
        this.addExit = addExit;

        // Lines 652-667: the page top resets for a list that fits, and is
        // pulled back to idx, or to 0 when past the end.
        FirstVisible = this.members.Length <= rows ? 0 : firstVisible;
        if (FirstVisible > selection)
        {
            FirstVisible = selection;
        }
        if (FirstVisible > this.members.Length)
        {
            FirstVisible = 0;
        }

        // Lines 668-669: Inc(idx) then MoveLine(False).
        // SOURCE DEFECT: with idx 0 and a level heading as member 0, the
        // step back lands on the heading and SkipLabels wraps upward to the
        // page's last line, so the highlight starts on the last visible
        // spell, not the first.
        Selection = selection + 1;
        MoveLine(down: false);
    }

    public IReadOnlyList<LabeledVerticalMenuMember> Members => members;

    public int Rows { get; }

    /// <summary>The highlighted member (idx), counting labels.</summary>
    public int Selection { get; private set; }

    /// <summary>The page's first member (firstVisibleIndex).</summary>
    public int FirstVisible { get; private set; }

    public IReadOnlyList<LabeledVerticalMenuMember> VisibleMembers =>
        members.Skip(FirstVisible).Take(Rows).ToArray();

    /// <summary>
    /// Takes the highlight and the page top from the shared vertical menu that showed this list, so the list the session builds next keeps
    /// the position (camp.pas:483, menuIndex).
    /// </summary>
    public void Restore(int selection, int firstVisible)
    {
        Selection = Math.Clamp(selection, 0, members.Length - 1);
        FirstVisible = Math.Clamp(firstVisible, 0, members.Length - 1);
    }

    /// <summary>Line 676: Next when a later page exists.</summary>
    public bool HasNextPage => members.Length - Rows > FirstVisible;

    /// <summary>Prev when any member lies above the page.</summary>
    // DECIDED (user, 2026-12-23): menucore.pas:689 (CoK) offers Prev only when firstVisibleIndex > labelCount, so a page that starts one
    // row below a single heading (a list one row longer than the page, after Next clamps the top to count - rows) has no Prev and its
    // heading can never be shown again. The port offers Prev whenever the page top is past the first member (a SOURCE DEFECT, fixed on
    // the user's instruction, as in DKK); Prev then pages up to the start of the list.
    public bool HasPreviousPage => FirstVisible > 0;

    /// <summary>Lines 674-684: the bottom-row command menu.</summary>
    public string CommandText =>
        commands +
        (HasNextPage ? " Next" : string.Empty) +
        (HasPreviousPage ? " Prev" : string.Empty) +
        (addExit ? " Exit" : string.Empty);

    /// <summary>
    /// MoveLine (lines 614-634): one member down or up, wrapping within the
    /// page (and to the list's end), then off labels.
    /// </summary>
    public void MoveLine(bool down)
    {
        var count = members.Length;
        if (down)
        {
            Selection++;
            if (FirstVisible + Rows - 1 < Selection)
            {
                Selection = FirstVisible;
            }
            if (count - 1 < Selection)
            {
                Selection = FirstVisible;
            }
        }
        else
        {
            Selection--;
            if (Selection < FirstVisible)
            {
                Selection = FirstVisible + Rows - 1;
            }
            if (count - 1 < Selection)
            {
                Selection = count - 1;
            }
        }
        SkipLabels(down);
    }

    /// <summary>
    /// MovePage (lines 594-611): turns a page, keeping the highlight on the
    /// same row, then moves it off labels.
    /// </summary>
    public void MovePage(bool down)
    {
        var count = members.Length;
        var relative = Selection - FirstVisible;
        if (down)
        {
            FirstVisible += Rows;
            if (count - Rows < FirstVisible)
            {
                FirstVisible = count - Rows;
            }
        }
        else
        {
            FirstVisible -= Rows;
        }
        if (FirstVisible < 0)
        {
            // Line 604 clamps only the upward turn; a short list paged down
            // reaches here with count - rows below 0, where the source's
            // FindListMember would return nil. Stay on the first page.
            FirstVisible = 0;
        }
        Selection = Math.Min(FirstVisible + relative, count - 1);
        SkipLabels(down);
    }

    /// <summary>
    /// SkipLabels (lines 568-591): off labels, wrapping within the page, for
    /// at most a page of steps.
    /// </summary>
    private void SkipLabels(bool down)
    {
        var count = members.Length;
        for (var step = 0;
             step < Rows && members[Selection].IsLabel;
             step++)
        {
            if (down)
            {
                Selection++;
                if (FirstVisible + Rows - 1 < Selection)
                {
                    Selection = FirstVisible;
                }
                if (count - 1 < Selection)
                {
                    Selection = FirstVisible;
                }
            }
            else
            {
                Selection--;
                if (Selection < FirstVisible)
                {
                    Selection = FirstVisible + Rows - 1;
                }
                if (count - 1 < Selection)
                {
                    Selection = count - 1;
                }
            }
        }
    }
}
