namespace ModernGoldBox.Core.Scripting;

/// <summary>
/// The script's six comparison flags (GDVars.cmpFlags), in the order its conditional commands test them: equal, not equal,
/// less, greater, less or equal, greater or equal.
/// </summary>
public static class ScriptComparison
{
    public const int Count = 6;

    /// <summary>
    /// eclmenu.pas:EclCompareStr and EclCompareInt (CoK 985-1005, DKK 803-823): sets all six from how the left operand
    /// compares with the right: below, at or above zero.
    /// </summary>
    public static void Set(bool[] flags, int order)
    {
        ArgumentNullException.ThrowIfNull(flags);
        flags[0] = order == 0;
        flags[1] = order != 0;
        flags[2] = order < 0;
        flags[3] = order > 0;
        flags[4] = order <= 0;
        flags[5] = order >= 0;
    }

    /// <summary>A yes or no test, such as a search that found something: only "equal" or only "not equal" is set.</summary>
    public static void SetMatch(bool[] flags, bool matched)
    {
        ArgumentNullException.ThrowIfNull(flags);
        Array.Fill(flags, false);
        flags[matched ? 0 : 1] = true;
    }
}
