using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclEventResponse(
    ushort? Number = null,
    string? Text = null,
    CombatOutcome? CombatOutcome = null,
    bool? Found = null,
    ushort? SourceCombatResult = null,
    ushort? MonstersDefeated = null,
    bool PartyDefeated = false,
    bool ResetPostCombatFlags = true,
    bool? BankFlagRaised = null,
    bool ServiceCompleted = false);
