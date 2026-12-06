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

        var (partyFled, partyDefeated, combatWon) =
            DetermineResults(party, duel, reviveZone);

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

    public static ushort GetSourceCombatResult(
        Party party,
        IEnumerable<CombatantState> combatants,
        bool duel,
        bool reviveZone,
        bool demo = false)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(combatants);
        var (fled, defeated, _) = DetermineResults(party, duel, reviveZone);
        if (!demo && defeated)
        {
            return 0x80;
        }
        if (!demo && fled)
        {
            return 0x81;
        }
        return combatants.Any(combatant =>
            IsRemovedCreature(combatant) &&
            combatant.Character.Status == CreatureStatus.Running)
            ? (ushort)1
            : (ushort)0;
    }

    public static ushort CountDefeatedCreatures(
        IEnumerable<CombatantState> combatants)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        return checked((ushort)combatants.Count(combatant =>
            IsRemovedCreature(combatant) && !combatant.Character.InPlay));
    }

    private static bool IsRemovedCreature(CombatantState combatant) =>
        !combatant.IsPartyMember || combatant.Character.Runtime.Hostile == 1;

    private static (bool Fled, bool Defeated, bool Won) DetermineResults(
        Party party,
        bool duel,
        bool reviveZone)
    {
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
                    member.Runtime.Hostile == 0 &&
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

        return (partyFled, partyDefeated, combatWon);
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
