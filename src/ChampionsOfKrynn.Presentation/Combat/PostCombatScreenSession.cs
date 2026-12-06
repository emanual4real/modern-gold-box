using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class PostCombatScreenSession
{
    private readonly Party party;

    public PostCombatScreenSession(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        bool duel = false,
        bool reviveZone = false)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(combatants);
        Combat = combat;
        Resolution = PostCombatResolver.Resolve(
            party,
            duel,
            reviveZone,
            combatants);
        ExperienceAwards = AwardExperience(combatants, duel);
        (SourceCombatResult, MonstersDefeated, BankFlagRaised) =
            PostCombatResolver.CompleteCreatureCleanup(
                party, combatants, Resolution, duel, reviveZone);
    }

    public CombatEncounterResult Combat { get; }

    public PostCombatResolution Resolution { get; }
    public ushort SourceCombatResult { get; }
    public ushort MonstersDefeated { get; }
    public bool BankFlagRaised { get; }

    public IReadOnlyDictionary<CharacterId, int>
        ExperienceAwards { get; }

    public bool ReturnRequested { get; private set; }

    public IReadOnlyList<string> MemberLines =>
        party.Members
            .Select(member =>
                $"{member.Identity.Name} HP " +
                $"{member.CurrentHitPoints}/" +
                $"{member.MaximumHitPoints} {member.Status}")
            .ToArray();

    public void Activate() => ReturnRequested = true;

    private IReadOnlyDictionary<CharacterId, int>
        AwardExperience(
            IReadOnlyList<CombatantState> combatants,
            bool duel)
    {
        if (Resolution.Outcome != CombatOutcome.PlayerVictory ||
            party.Members.Count == 0)
        {
            return new Dictionary<CharacterId, int>();
        }

        var recipients = party.Members.Count(member =>
            member.InPlay &&
            member.Status != CreatureStatus.Animated);
        if (recipients == 0)
        {
            return new Dictionary<CharacterId, int>();
        }

        var share = duel
            ? PostCombatExperienceCalculator.CalculateDuelShare(
                party.Current ?? throw new InvalidOperationException("A duel requires a current character."))
            : PostCombatExperienceCalculator.CalculateLootShare(
                combatants
                    .Where(combatant =>
                        combatant.Side == CombatSide.Enemy),
                Money.Empty,
                [],
                recipients);
        return PostCombatExperienceCalculator.Award(
            party,
            share,
            withholdExperience: false);
    }
}
