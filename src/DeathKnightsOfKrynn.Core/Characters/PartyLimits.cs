using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary><see cref="PartyAdditionRules"/> over DKK's party.</summary>
public static class PartyLimits
{
    // The first character always joins (chargen.pas:1251).
    public static PartyAdditionFailure CanAdd(
        IReadOnlyList<DeathKnightsCharacter> party, DeathKnightsCharacter candidate, bool paladinRefusals = true) =>
        party.Count == 0
            ? PartyAdditionFailure.None
            : PartyAdditionRules.Check(Read(candidate), [.. party.Select(Read)], party.Count, paladinRefusals);

    private static PartyCandidate Read(DeathKnightsCharacter character) =>
        new(
            character.Identity.Name,
            character.Identity.CreatureId,
            character.Identity.Npc,
            character.Identity.Alignment,
            character.Progression.ClassLevels[(int)CharacterClass.Paladin] > 0,
            character.Progression.ClassLevels[(int)CharacterClass.Ranger] > 0);

    /// <summary>
    /// Offers each character in turn; those refused are returned with the reason. The first character always joins (chargen.pas:1251).
    /// </summary>
    public static (List<DeathKnightsCharacter> Party, List<(DeathKnightsCharacter Character, PartyAdditionFailure Reason)> Refused) Fill(
        IEnumerable<DeathKnightsCharacter> candidates)
    {
        var party = new List<DeathKnightsCharacter>();
        var refused = new List<(DeathKnightsCharacter, PartyAdditionFailure)>();
        foreach (var candidate in candidates)
        {
            // DECIDED (user, 2026-12-26): an imported party was already travelling together, so the Paladin refusals do not apply.
            var result = CanAdd(party, candidate, paladinRefusals: false);
            if (result == PartyAdditionFailure.None)
            {
                party.Add(candidate);
            }
            else
            {
                refused.Add((candidate, result));
            }
        }

        return (party, refused);
    }
}
