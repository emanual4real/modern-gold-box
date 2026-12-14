namespace ChampionsOfKrynn.Core.Combat;

/// <param name="ReadKey">combatai.pas:606-648 CheckKeystroke's input: the
/// first key waiting, if any, with the rest of the buffer discarded
/// (GameIo.FlushKeys). Null reads no key.</param>
public sealed record CombatEncounterOptions(
    int HostileHitPointPercent = 100,
    int HostileMoraleBase = 0,
    int MaximumRounds = 15,
    bool AllowTurnUndead = false,
    byte SurpriseMask = 0,
    bool AntiMagic = false,
    bool MagicEnabled = false,
    byte? PartyFacing = null,
    Func<CombatAiKey>? ReadKey = null);
