using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class PostCombatResolver
{
    public static PostCombatResolution Resolve(
        Party party,
        bool duel,
        bool reviveZone,
        IReadOnlyList<CombatantState>? combatants = null)
    {
        ArgumentNullException.ThrowIfNull(party);

        var effectsRemoved =
            new Dictionary<CharacterId, IReadOnlyList<EffectId>>();
        var experienceRecipients = new List<CharacterId>();
        var (partyFled, partyDefeated, combatWon) =
            DetermineResults(
                party,
                duel,
                reviveZone,
                effectsRemoved,
                combatants,
                experienceRecipients);

        var removedMembers = new List<CharacterId>();
        if (partyDefeated)
        {
            var removed = party.RemoveWhere(_ => true);
            // postcbt.pas, line 249: partySize := 0 after the removals.
            party.SizeWord = 0;
            removedMembers.AddRange(
                removed.Select(member => member.Identity.Id));
            return new(
                CombatOutcome.PlayerDefeat,
                partyFled,
                true,
                effectsRemoved,
                removedMembers,
                experienceRecipients);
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
            removedMembers,
            experienceRecipients);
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

    public static (ushort SourceCombatResult, ushort MonstersDefeated, bool BankFlagRaised) CompleteCreatureCleanup(
        Party party,
        IReadOnlyList<CombatantState> combatants,
        PostCombatResolution resolution,
        bool duel,
        bool reviveZone)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(combatants);
        ArgumentNullException.ThrowIfNull(resolution);
        var remaining = RemainingCombatants(party, combatants).ToArray();
        var removedCreatures = remaining.Where(IsRemovedCreature).ToArray();
        var defeated = CountDefeatedCreatures(remaining);
        var bankFlagRaised = removedCreatures.FirstOrDefault() is { Character.InPlay: false };
        var result = resolution.PartyDestroyed
            ? (ushort)0x80
            : resolution.PartyFled
                ? (ushort)0x81
                : (duel || reviveZone && removedCreatures.Length != 0) &&
                  resolution.Outcome != CombatOutcome.PlayerVictory
                    ? (ushort)0x80
                    : removedCreatures.Any(combatant =>
                        combatant.Character.Status == CreatureStatus.Running)
                        ? (ushort)1
                        : (ushort)0;
        party.RemoveWhere(member => member.Runtime.Hostile == 1);
        party.TrySelectIndex(0);
        return (result, defeated, bankFlagRaised);
    }

    public static bool ShouldRaiseBankFlag(
        Party party,
        IReadOnlyList<CombatantState> combatants)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(combatants);
        return RemainingCombatants(party, combatants)
            .FirstOrDefault(IsRemovedCreature) is { Character.InPlay: false };
    }

    private static IEnumerable<CombatantState> RemainingCombatants(
        Party party,
        IReadOnlyList<CombatantState> combatants) =>
        party.Members.SelectMany(member => combatants.Where(combatant =>
            combatant.IsPartyMember && ReferenceEquals(combatant.Character, member)))
            .Concat(combatants.Where(combatant => !combatant.IsPartyMember));

    private static bool IsRemovedCreature(CombatantState combatant) =>
        !combatant.IsPartyMember || combatant.Character.Runtime.Hostile == 1;

    private static (bool Fled, bool Defeated, bool Won) DetermineResults(
        Party party,
        bool duel,
        bool reviveZone,
        Dictionary<CharacterId, IReadOnlyList<EffectId>>? effectsRemoved = null,
        IReadOnlyList<CombatantState>? combatants = null,
        List<CharacterId>? experienceRecipients = null)
    {
        var partyFled = party.Members.Any(
            member => member.Status == CreatureStatus.Running);
        var alive = (combatants is null
            ? party.Members
            : combatants.Select(combatant => combatant.Character)).Any(member =>
            member.InPlay ||
            member.Status is
                CreatureStatus.Unconscious or
                CreatureStatus.Running or
                CreatureStatus.Dying);
        var partyDefeated = !duel &&
            !(reviveZone && alive);
        var combatWon = false;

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
            if (member.Status is CreatureStatus.Animated or CreatureStatus.Okay)
            {
                combatWon = true;
                partyFled = false;
            }
            // postcbt.pas:205-206 counts nonAnimCount here, before this
            // member's effects go and before survivors are restored, and
            // AwardExperience (lines 115-121) runs before that restoration
            // too: a member unconscious, dying or running at the end of the
            // fight earns nothing and is not in the divisor.
            if (member.InPlay &&
                member.Status != CreatureStatus.Animated)
            {
                experienceRecipients?.Add(member.Identity.Id);
            }
            if (effectsRemoved is not null)
            {
                var combatant = combatants?.FirstOrDefault(candidate =>
                    candidate.IsPartyMember && ReferenceEquals(candidate.Character, member));
                var removed = member.RemovePostCombatEffects(combatant is null
                    ? null
                    : effect => CombatEffectLifecycleService.ApplyRemoval(combatant, effect));
                if (removed.Count > 0)
                {
                    effectsRemoved.Add(member.Identity.Id, removed);
                }
            }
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
