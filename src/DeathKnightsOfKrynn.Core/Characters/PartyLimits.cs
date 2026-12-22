namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>The outcome of offering a character to a party.</summary>
public enum AddToPartyResult
{
    Added,
    AlreadyInParty,
    TooManyPlayers,
    PartyFull,
    TooManyRangers,
}

/// <summary>chargen.pas (DKK) AddCharacterMenu 1206-1270: who may join the party.</summary>
public static class PartyLimits
{
    public const int MaxPlayers = 6;
    public const int MaxMembers = 8;
    public const int MaxRangers = 3;
    private const byte NonPlayer = 0x80;
    private const int Ranger = 4;

    /// <summary>
    /// Whether <paramref name="candidate"/> may join <paramref name="party"/>: not already in it (the same name and creature identity), a
    /// player character only with fewer than six player characters in it, an NPC only with fewer than eight members, and a ranger only
    /// with fewer than three rangers in it.
    /// </summary>
    // SOURCE DEFECT: chargen.pas:1259-1263 test the member count only for an NPC, so a player character can join a party of eight (five
    // players and three NPCs) as the sixth player, giving nine members. Kept as it is.
    // SOURCE DEFECT: chargen.pas:1255-1258 count players and rangers only up to the first member matching the candidate, which matters only
    // when one matches, and then the candidate is refused anyway.
    public static AddToPartyResult CanAdd(IReadOnlyList<DeathKnightsCharacter> party, DeathKnightsCharacter candidate)
    {
        if (party.Count == 0)
        {
            return AddToPartyResult.Added;
        }

        var players = 0;
        var rangers = 0;
        foreach (var member in party)
        {
            if (member.Identity.Name == candidate.Identity.Name && member.Identity.CreatureId == candidate.Identity.CreatureId)
            {
                return AddToPartyResult.AlreadyInParty;
            }

            if (member.Identity.Npc < NonPlayer)
            {
                players++;
            }

            if (member.Progression.ClassLevels[Ranger] > 0)
            {
                rangers++;
            }
        }

        var fits = candidate.Identity.Npc < NonPlayer ? players < MaxPlayers : party.Count < MaxMembers;
        var isRanger = candidate.Progression.ClassLevels[Ranger] > 0;
        if (isRanger && rangers >= MaxRangers)
        {
            return AddToPartyResult.TooManyRangers;
        }

        if (!fits)
        {
            return candidate.Identity.Npc < NonPlayer ? AddToPartyResult.TooManyPlayers : AddToPartyResult.PartyFull;
        }

        return AddToPartyResult.Added;
    }

    /// <summary>
    /// Offers each character in turn; those refused are returned with the reason. The first character always joins (chargen.pas:1251).
    /// </summary>
    public static (List<DeathKnightsCharacter> Party, List<(DeathKnightsCharacter Character, AddToPartyResult Reason)> Refused) Fill(
        IEnumerable<DeathKnightsCharacter> candidates)
    {
        var party = new List<DeathKnightsCharacter>();
        var refused = new List<(DeathKnightsCharacter, AddToPartyResult)>();
        foreach (var candidate in candidates)
        {
            var result = CanAdd(party, candidate);
            if (result == AddToPartyResult.Added)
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
