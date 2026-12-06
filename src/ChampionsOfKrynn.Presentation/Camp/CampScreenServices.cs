using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed record CampScreenServices(
    Func<CampSession, char, bool, string> SaveParty);
