using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampRestEvent(
    CampRestEventKind Kind,
    CampSpellCompletion? Completion = null,
    bool PartyChanged = false,
    CreatureMessage? Message = null);
