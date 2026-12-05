using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Formats.Saves;

public sealed record LegacyGameSaveLoadResult(
    LegacyGameSave Save,
    CampSession Session);
