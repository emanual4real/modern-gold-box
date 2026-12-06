using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record TauntResult(
    IReadOnlyList<Character> Affected,
    IReadOnlyList<string> Messages);
