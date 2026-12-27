namespace ModernGoldBox.Core.Characters;

/// <summary>Why a character may not join the party.</summary>
public enum PartyAdditionFailure
{
    None,
    Duplicate,
    PlayerLimit,
    PartyLimit,
    PaladinWithEvil,
    RangerLimit,
    EvilWithPaladin,
}

/// <summary>What joining reads of a character.</summary>
public readonly record struct PartyCandidate(
    string Name, byte CreatureId, byte Npc, sbyte Alignment, bool IsPaladin, bool IsRanger);

/// <summary>chargen.pas:AddCharacterMenu (CoK 1197-1235, DKK 1255-1275): who may join the party.</summary>
public static class PartyAdditionRules
{
    public const int MaxPlayers = 6;
    public const int MaxMembers = 8;
    public const int MaxRangers = 3;
    public const byte NonPlayer = 0x80;
    public const string TooManyRangersText = "too many rangers in your party";
    public const string PaladinWithEvilText = "paladins do not join with evil scum";

    public static string NoEvilText(string paladinName) => paladinName + " will tolerate no evil!";

    public static bool IsEvil(sbyte alignment) => (byte)((alignment + 1) % 3) == 0;

    /// <summary>
    /// A character already in the party (the same name and creature id) is refused; so is a Paladin while an evil character is
    /// in it, an evil character while a Paladin is (neither counting an evil NPC), a fourth Ranger, a seventh player character, and an NPC once the party
    /// counts eight. The first refusal with a message wins over the silent limits, as the source chooses what to print.
    /// </summary>
    /// <param name="partySize">The party size the NPC limit reads.</param>
    /// <param name="paladinRefusals">False to skip the two Paladin refusals and keep the other limits.</param>
    // DECIDED (user, 2026-12-26): the two Paladin refusals are CoK's (chargen.pas:1219-1235); DKK's add menu (chargen.pas:1259-1275
    // there) has neither, and takes them here.
    // DECIDED (user, 2026-12-26): an evil NPC is outside both refusals, in both games. It does not keep a Paladin out, and
    // a Paladin does not keep it out; the source counts it in both.
    // SOURCE DEFECT: the member count is tested only for an NPC, so a player character can join a party of eight (five players
    // and three NPCs) as the sixth player. Kept.
    public static PartyAdditionFailure Check(
        PartyCandidate candidate, IReadOnlyList<PartyCandidate> party, int partySize, bool paladinRefusals = true)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (party.Any(member => member.Name == candidate.Name && member.CreatureId == candidate.CreatureId))
        {
            return PartyAdditionFailure.Duplicate;
        }

        if (paladinRefusals && candidate.IsPaladin && party.Any(IsEvilPlayer))
        {
            return PartyAdditionFailure.PaladinWithEvil;
        }

        if (candidate.IsRanger && party.Count(member => member.IsRanger) >= MaxRangers)
        {
            return PartyAdditionFailure.RangerLimit;
        }

        if (paladinRefusals && IsEvilPlayer(candidate) && party.Any(member => member.IsPaladin))
        {
            return PartyAdditionFailure.EvilWithPaladin;
        }

        if (candidate.Npc < NonPlayer)
        {
            return party.Count(member => member.Npc < NonPlayer) >= MaxPlayers
                ? PartyAdditionFailure.PlayerLimit
                : PartyAdditionFailure.None;
        }

        return partySize >= MaxMembers ? PartyAdditionFailure.PartyLimit : PartyAdditionFailure.None;
    }

    /// <summary>What to say of a refusal, or null when the source says nothing.</summary>
    /// <param name="paladinName">The name of the party's paladin, asked for only when the message names one.</param>
    public static string? Message(PartyAdditionFailure failure, Func<string> paladinName)
    {
        ArgumentNullException.ThrowIfNull(paladinName);
        return failure switch
        {
            PartyAdditionFailure.PaladinWithEvil => PaladinWithEvilText,
            PartyAdditionFailure.RangerLimit => TooManyRangersText,
            PartyAdditionFailure.EvilWithPaladin => NoEvilText(paladinName()),
            _ => null,
        };
    }

    private static bool IsEvilPlayer(PartyCandidate character) => character.Npc < NonPlayer && IsEvil(character.Alignment);
}
