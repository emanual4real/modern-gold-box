namespace ChampionsOfKrynn.Core.Combat;

/// <param name="HostileHitPointPercent">GDVars.hostileHpPct carried into
/// <see cref="CombatEncounterCoordinator.Run"/>'s combat; the session keeps
/// it only when no hostile has maximum hit points
/// (<see cref="CombatSession.Start"/>). Turns read
/// <see cref="CombatSession.HostileHitPointPercent"/>.</param>

/// <param name="ReadKey">combatai.pas:606-648 CheckKeystroke's input: the
/// first key waiting, if any, with the rest of the buffer discarded
/// (GameIo.FlushKeys). Null reads no key.</param>
/// <param name="DeveloperUnlocked">The second command-line parameter
/// matched the developer password (GDVars.cmpStr, modeinit.pas:10), which
/// cbtacts.pas:1970 VictoryCheat requires. Off by default.</param>
public sealed record CombatEncounterOptions(
    int HostileHitPointPercent = 100,
    int HostileMoraleBase = 0,
    int MaximumRounds = 15,
    bool AllowTurnUndead = false,
    byte SurpriseMask = 0,
    bool AntiMagic = false,
    bool MagicEnabled = false,
    byte? PartyFacing = null,
    Func<CombatAiKey>? ReadKey = null,
    bool DeveloperUnlocked = false);
