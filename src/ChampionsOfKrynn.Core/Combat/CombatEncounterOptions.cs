namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEncounterOptions(
    int HostileHitPointPercent = 100,
    int HostileMoraleBase = 0,
    int MaximumRounds = 15,
    bool AllowTurnUndead = false,
    byte SurpriseMask = 0,
    bool AntiMagic = false,
    bool MagicEnabled = false,
    byte? PartyFacing = null);
