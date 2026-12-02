using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record PostCombatResolution(
    CombatOutcome Outcome,
    bool PartyFled,
    bool PartyDestroyed,
    IReadOnlyDictionary<CharacterId, IReadOnlyList<EffectId>> EffectsRemoved,
    IReadOnlyList<CharacterId> RemovedMembers);
