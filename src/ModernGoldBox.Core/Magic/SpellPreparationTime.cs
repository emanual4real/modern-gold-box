namespace ModernGoldBox.Core.Magic;

/// <summary>
/// The tally of camp.pas:CampSpellPrepTime (CoK 52-92, DKK 54-93). The game adds the level of each spell waiting to be memorized
/// or scribed; which spells count is the game's.
/// </summary>
public sealed class SpellPreparationTime
{
    private byte memorizedLevels;
    private byte scribedLevels;
    private int highestLevel;

    /// <summary>A level 0 spell being memorized counts as level 1.</summary>
    // SOURCE DEFECT: the level totals are Bytes and wrap at 256 (CoK camp.pas:57-59, DKK camp.pas:58-61).
    public void AddMemorized(int level)
    {
        level = Math.Max(level, 1);
        highestLevel = Math.Max(highestLevel, level);
        memorizedLevels = unchecked((byte)(memorizedLevels + level));
    }

    public void AddScribed(int level)
    {
        highestLevel = Math.Max(highestLevel, level);
        scribedLevels = unchecked((byte)(scribedLevels + level));
    }

    /// <summary>The wait before the first spell: none with nothing to prepare, 4 hours, or 6 with a spell above level 2.</summary>
    public byte BaseHours => (byte)(highestLevel > 2 ? 6 : memorizedLevels > 0 || scribedLevels > 0 ? 4 : 0);

    /// <summary>The whole time: the wait plus 15 minutes a spell level.</summary>
    public int Minutes => BaseHours * 60 + memorizedLevels * 15 + scribedLevels * 15;
}
