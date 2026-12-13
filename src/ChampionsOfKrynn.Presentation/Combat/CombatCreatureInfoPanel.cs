namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The combat side panel's rows 1-21 and GDVars.panelDirty: a print
/// (charhlp.pas:606-641 CombatPrintCreatureInfo) redraws the panel only
/// while it is dirty, then clears the mark, so the panel keeps the last
/// creature printed.
/// </summary>
public sealed class CombatCreatureInfoPanel
{
    public bool Dirty { get; private set; }

    public IReadOnlyList<CombatPanelLine> Lines { get; private set; } = [];

    /// <summary>GDVars.panelDirty := 1.</summary>
    public void MarkDirty() => Dirty = true;

    /// <summary>
    /// CombatPrintCreatureInfo: when dirty, clears the mark and shows
    /// <paramref name="lines"/>; otherwise leaves the panel. Returns
    /// whether it printed.
    /// </summary>
    public bool Print(IReadOnlyList<CombatPanelLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (!Dirty)
        {
            return false;
        }
        Dirty = false;
        Lines = lines;
        return true;
    }

    /// <summary>
    /// Border.ClearBox(23, 1, 38, 21), as ManualAimCursor does with no
    /// creature under the cursor (cbtacts.pas:1659).
    /// </summary>
    public void ClearBox() => Lines = [];

    public void Reset()
    {
        Dirty = false;
        Lines = [];
    }
}
