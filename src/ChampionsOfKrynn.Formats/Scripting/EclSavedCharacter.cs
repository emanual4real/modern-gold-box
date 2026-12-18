using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// GDVars.savedChar and GDVars.restoreChar (gdvars.pas, lines 24-25 and 35):
/// the character that becomes current again after a script picks another
/// one, and whether EXIT or PROGRAM should restore it.
/// </summary>
public sealed class EclSavedCharacter
{
    private readonly Party party;

    public EclSavedCharacter(Party party)
    {
        this.party = party ?? throw new ArgumentNullException(nameof(party));
    }

    /// <summary>GDVars.savedChar.</summary>
    public Character? Saved { get; private set; }

    /// <summary>GDVars.restoreChar &lt;&gt; 0.</summary>
    public bool RestorePending { get; private set; }

    /// <summary>
    /// GDVars.savedChar := GDVars.curChar (eclvm.pas, lines 1841, 2029,
    /// 2057, 2104 and 2124).
    /// </summary>
    public void Save() => Saved = party.Current;

    /// <summary>
    /// GDVars.restoreChar := 1 (eclvm.pas:EclLoadCharacter, line 182).
    /// </summary>
    public void MarkRestorePending() => RestorePending = true;

    /// <summary>
    /// GDVars.restoreChar := 0 (eclvm.pas:GameLoop, line 2062).
    /// </summary>
    public void ClearRestorePending() => RestorePending = false;

    /// <summary>
    /// eclvm.pas:EclExit, lines 59-62, and EclProgram, lines 1802-1805:
    /// when restoreChar is set, the saved character becomes current and
    /// the flag is cleared.
    /// </summary>
    public void RestoreIfPending()
    {
        if (!RestorePending)
        {
            return;
        }

        Restore();
        RestorePending = false;
    }

    /// <summary>
    /// GDVars.curChar := GDVars.savedChar (eclvm.pas:NewEclDone, line 2043,
    /// whatever restoreChar holds).
    /// </summary>
    public void Restore()
    {
        // SOURCE DEFECT: eclvm.pas, lines 60 and 2043 assign savedChar
        // without checking that it is still in the party. A member removed
        // after the save (chargen.pas:RemoveCreature frees the record,
        // lines 1242-1267; LOAD CHARACTER's removal, eclvm.pas, lines
        // 199-201, clears only restoreChar, which line 2043 does not test)
        // leaves curChar pointing at freed memory. C# has no freed record
        // to point at, so the port keeps the current character instead.
        // PORT DEFECT: the same check keeps the current character when
        // savedChar was nil (an empty party at the save) and members were
        // added since; the source makes curChar nil.
        if (Saved is not null)
        {
            party.TrySelect(Saved);
        }
    }
}
