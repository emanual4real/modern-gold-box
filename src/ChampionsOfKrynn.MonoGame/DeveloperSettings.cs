namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// Stands in for the original developer password: the second command-line
/// parameter matching GDVars.cmpStr (modeinit.pas:10, nameParts[41]).
/// The port does not ask for the password itself; this switch replaces it.
/// </summary>
public sealed class DeveloperSettings
{
    /// <summary>
    /// True acts as if ParamStr(2) = cmpStr. For now only combat's Alt-X
    /// victory cheat reads it (cbtacts.pas:1970). The source's other
    /// password checks (chargen.pas:238, explore.pas:340, fixmain.pas:115)
    /// do not use it yet.
    /// </summary>
    public bool Unlocked { get; init; }

    /// <summary>
    /// A testing aid, not source behavior: camp saves never ask the
    /// every-tenth-save rule book question (camp.pas:1161-1166). Takes
    /// effect only when <see cref="Unlocked"/> is true.
    /// </summary>
    public bool SkipSaveRuleBookCheck { get; init; }

    /// <summary>
    /// A testing aid, not source behavior: combat's presentation timers
    /// (message steps, pauses, flashes, flights and bottom-line holds) run
    /// this many times slower than the source's Delay and PauseOnly
    /// timings. 1 keeps the source timing; allowed 1 to 20.
    /// </summary>
    public double CombatPresentationSlowdown { get; init; } = 1;
}
