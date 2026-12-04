using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record NoncombatTargetSelection(
    IReadOnlyList<Character> Targets,
    bool CastAllowed);
