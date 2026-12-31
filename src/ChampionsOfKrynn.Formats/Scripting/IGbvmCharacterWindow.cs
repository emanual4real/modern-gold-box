namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The zone-1 words that read or change the current character rather than
/// the zone's own storage (eclmenu.pas:SpecialReadZ1, lines 485-570, and
/// SpecialWriteZ1, lines 578-642).
/// </summary>
public interface IGbvmCharacterWindow
{
    /// <summary>
    /// Reads the character field at a zone-1 word offset.
    /// </summary>
    /// <returns>False for an ordinary zone-1 word.</returns>
    bool TryRead(ushort offset, out ushort value);

    /// <summary>
    /// Applies the side effect of a zone-1 write. The caller has already
    /// stored the word in the zone.
    /// </summary>
    void Write(ushort offset, ushort value);

    /// <summary>Renames the current character.</summary>
    /// <returns>False when nothing was renamed, so the string is stored as words.</returns>
    bool TryRename(string name);

    /// <summary>The current character's name, if there is one.</summary>
    string? ReadName() => null;
}
