using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclCombatEventHandler : IEclEventHandler
{
    private readonly Party party;
    private readonly EclEncounterState encounter;
    private readonly EclCombatEncounterFactory factory;
    private readonly ICombatArenaMap arena;
    private readonly IRandom random;
    private readonly byte roundLimit;
    private readonly Func<int, CombatPosition> enemyPosition;
    private readonly IEclEventHandler? next;

    public CombatEncounterResult? LastEncounter { get; private set; }

    public EclCombatEventHandler(
        Party party,
        EclEncounterState encounter,
        EclCombatEncounterFactory factory,
        ICombatArenaMap arena,
        IRandom random,
        byte roundLimit = 15,
        Func<int, CombatPosition>? enemyPosition = null,
        IEclEventHandler? next = null)
    {
        this.party = party ?? throw new ArgumentNullException(nameof(party));
        this.encounter = encounter ??
            throw new ArgumentNullException(nameof(encounter));
        this.factory = factory ??
            throw new ArgumentNullException(nameof(factory));
        this.arena = arena ??
            throw new ArgumentNullException(nameof(arena));
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        ArgumentOutOfRangeException.ThrowIfZero(roundLimit);
        this.roundLimit = roundLimit;
        this.enemyPosition = enemyPosition ??
            (index => new(3 + index, 1));
        this.next = next;
    }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        ArgumentNullException.ThrowIfNull(session);
        if (eclEvent.Kind != EclEventKind.Combat)
        {
            return next?.Handle(eclEvent, session);
        }

        var partyCombatants = party.Members.Select(member =>
            new CombatantState(
                member,
                CombatSide.Player,
                new(
                    1 + member.Identity.Id.Value % 3,
                    1),
                isPartyMember: true)).ToArray();
        foreach (var combatant in partyCombatants)
        {
            combatant.SetPrimaryWeapon(
                new(2, 1, 8));
        }

        var combatants = factory.CreateCombatants(
            encounter,
            partyCombatants,
            enemyPosition);
        foreach (var combatant in combatants.Where(
            combatant => combatant.Side == CombatSide.Enemy))
        {
            combatant.SetPrimaryWeapon(
                new(2, 1, 4));
        }

        var combat = new CombatSession(
            combatants,
            random,
            roundLimit,
            arena);
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(random));
        LastEncounter = coordinator.Run(
            combat,
            new(
                MaximumRounds: roundLimit,
                SurpriseMask: encounter.SurpriseMask));
        return new(
            CombatOutcome: LastEncounter.Outcome.Outcome);
    }
}
