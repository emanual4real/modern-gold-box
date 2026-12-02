using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class PostCombatResolver
{
    public static PostCombatResolution Resolve(
        Party party,
        bool duel,
        bool reviveZone,
        bool flee)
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

        if (flee)
        {
            foreach (var member in party.Members)
            {
                if (member.Status == CreatureStatus.Running)
                {
                    member.Status = CreatureStatus.Okay;
                    member.InPlay = true;
                }
            }

            return new(
                CombatOutcome.Continuing,
                true,
                false,
                effectsRemoved);
        }

        var alive = party.Members.Any(member =>
            member.InPlay ||
            member.Status is
                CreatureStatus.Unconscious or
                CreatureStatus.Running or
                CreatureStatus.Dying);
        var partyDefeated = !duel &&
            !(reviveZone && alive);

        if (partyDefeated)
        {
            partyDefeated = !party.Members.Any(member =>
                member.InPlay &&
                member.Identity.Npc == 0 &&
                member.Status is
                    CreatureStatus.Okay or
                    CreatureStatus.Animated or
                    CreatureStatus.Running);
        }

        var combatWon = party.Members.Any(member =>
            member.InPlay &&
            member.Identity.Npc == 0 &&
            member.Status is
                CreatureStatus.Okay or
                CreatureStatus.Animated);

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

        if (partyDefeated)
        {
            return new(
                CombatOutcome.PlayerDefeat,
                false,
                true,
                effectsRemoved);
        }

        return new(
            combatWon
                ? CombatOutcome.PlayerVictory
                : CombatOutcome.Continuing,
            false,
            false,
            effectsRemoved);
    }
}
