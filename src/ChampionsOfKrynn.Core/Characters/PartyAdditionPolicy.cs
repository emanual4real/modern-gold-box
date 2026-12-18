namespace ChampionsOfKrynn.Core.Characters;

public static class PartyAdditionPolicy
{
    public static PartyAdditionFailure Check(
        Party party,
        Character candidate)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(candidate);
        if (party.Members.Any(member =>
            member.Identity.Name == candidate.Identity.Name &&
            member.Identity.CreatureId ==
                candidate.Identity.CreatureId))
        {
            return PartyAdditionFailure.Duplicate;
        }

        if (candidate.Identity.Npc < 0x80 &&
            party.Members.Count(member =>
                member.Identity.Npc < 0x80) >= 6)
        {
            return PartyAdditionFailure.PlayerLimit;
        }

        // chargen.pas:AddCharacterMenu, line 1218: an NPC joins while the
        // party-size word is below 8.
        if (candidate.Identity.Npc > 0x7F &&
            party.SizeWord >= 8)
        {
            return PartyAdditionFailure.PartyLimit;
        }

        var evilPresent = party.Members.Any(
            member => (byte)((member.Identity.Alignment + 1) % 3) == 0);
        var paladinPresent = party.Members.Any(
            member => member.Progression.ClassLevels[3] > 0);
        if (candidate.Progression.ClassLevels[3] > 0 && evilPresent)
        {
            return PartyAdditionFailure.PaladinWithEvil;
        }

        if (candidate.Progression.ClassLevels[4] > 0 &&
            party.Members.Count(
                member => member.Progression.ClassLevels[4] > 0) >= 3)
        {
            return PartyAdditionFailure.RangerLimit;
        }

        if ((byte)((candidate.Identity.Alignment + 1) % 3) == 0 &&
            paladinPresent)
        {
            return PartyAdditionFailure.EvilWithPaladin;
        }

        return PartyAdditionFailure.None;
    }
}
