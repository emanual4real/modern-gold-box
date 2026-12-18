using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

/// <param name="ExperienceRecipients">
/// The members in play and not animated while postcbt.pas:205-207
/// classified them, before survivors are restored (lines 213-251):
/// AwardExperience (lines 115-121) gives a share to these, and
/// DetermineLootExp divides by partySize - nonAnimCount, their count.
/// Null when the resolution was not built by
/// <see cref="PostCombatResolver.Resolve"/>; the calculator then reads
/// the members' current state.
/// </param>
public sealed record PostCombatResolution(
    CombatOutcome Outcome,
    bool PartyFled,
    bool PartyDestroyed,
    IReadOnlyDictionary<CharacterId, IReadOnlyList<EffectId>> EffectsRemoved,
    IReadOnlyList<CharacterId> RemovedMembers,
    IReadOnlyList<CharacterId>? ExperienceRecipients = null);
