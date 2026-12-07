using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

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
        ExperienceAwards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                Resolution,
                combatants,
                duel);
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
}
