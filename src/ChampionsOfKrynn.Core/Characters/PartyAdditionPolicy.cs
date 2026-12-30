using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary><see cref="PartyAdditionRules"/> over CoK's party.</summary>
public static class PartyAdditionPolicy
{
    public static PartyAdditionFailure Check(
        Party party,
        Character candidate)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(candidate);
        return PartyAdditionRules.Check(Read(candidate), [.. party.Members.Select(Read)], party.SizeWord);
    }

    private static PartyCandidate Read(Character character) =>
        new(
            character.Identity.Name,
            character.Identity.CreatureId,
            character.Identity.Npc,
            character.Identity.Alignment,
            character.Progression.ClassLevels[(int)CharacterClass.Paladin] > 0,
            character.Progression.ClassLevels[(int)CharacterClass.Ranger] > 0);
}
