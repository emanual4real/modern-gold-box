using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class PostCombatResolver
{
    public static PostCombatResolution Resolve(
        Party party,
        bool duel,
        bool reviveZone)
    {
        ArgumentNullException.ThrowIfNull(party);

        var effectsRemoved =
            new Dictionary<CharacterId, IReadOnlyList<EffectId>>();
        foreach (var member in party.Members)
        {
            var removed = member.RemovePostCombatEffects();
            if (removed.Count > 0)
            {
                effectsRemoved.Add(member.Identity.Id, removed);
            }
        }

        var partyFled = party.Members.Any(
            member => member.Status == CreatureStatus.Running);
        var alive = party.Members.Any(member =>
            member.InPlay ||
            member.Status is
                CreatureStatus.Unconscious or
                CreatureStatus.Running or
                CreatureStatus.Dying);
        var partyDefeated = !duel &&
            !(reviveZone && alive);

        foreach (var member in party.Members)
        {
            if (member.Status is (
                    CreatureStatus.Running or
                    CreatureStatus.Animated or
                    CreatureStatus.Okay) &&
                member.Identity.Npc < 0x80)
            {
                partyDefeated = false;
            }
        }

        var combatWon = party.Members.Any(member =>
            member.Status is
                CreatureStatus.Animated or
                CreatureStatus.Okay);
        if (combatWon)
        {
            partyFled = false;
        }

        var removedMembers = new List<CharacterId>();
        if (partyDefeated)
        {
            var removed = party.RemoveWhere(_ => true);
            removedMembers.AddRange(
                removed.Select(member => member.Identity.Id));
            return new(
                CombatOutcome.PlayerDefeat,
                partyFled,
                true,
                effectsRemoved,
                removedMembers);
        }

        if (partyFled)
        {
            var removed = party.RemoveWhere(
                member => member.Status != CreatureStatus.Running);
            removedMembers.AddRange(
                removed.Select(member => member.Identity.Id));
        }
        else
        {
            RestoreSurvivors(party, reviveZone);
        }

        if (partyFled)
        {
            foreach (var member in party.Members)
            {
                member.Status = CreatureStatus.Okay;
                member.InPlay = true;
            }
        }

        return new(
            combatWon
                ? CombatOutcome.PlayerVictory
                : CombatOutcome.Continuing,
            partyFled,
            false,
            effectsRemoved,
            removedMembers);
    }

    private static void RestoreSurvivors(
        Party party,
        bool reviveZone)
    {
        foreach (var member in party.Members)
        {
            switch (member.Status)
            {
                case CreatureStatus.Running:
                    member.Status = CreatureStatus.Okay;
                    member.InPlay = true;
                    break;
                case CreatureStatus.Dying:
                    if (reviveZone)
                    {
                        member.Status = CreatureStatus.Okay;
                        member.InPlay = true;
                        member.CurrentHitPoints = 1;
                    }
                    else
                    {
                        member.Status = CreatureStatus.Unconscious;
                    }
                    break;
                case CreatureStatus.Unconscious:
                    if (member.CurrentHitPoints > 0)
                    {
                        member.Status = CreatureStatus.Okay;
                        member.InPlay = true;
                    }
                    else if (reviveZone)
                    {
                        member.Status = CreatureStatus.Okay;
                        member.InPlay = true;
                        member.CurrentHitPoints = 1;
                    }
                    break;
            }
        }
    }
}
