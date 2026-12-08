using ChampionsOfKrynn.Core.Camp;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed record RestTimeDisplay(
    string Days,
    string Hours,
    string Minutes,
    RestTimeField? Highlight);
