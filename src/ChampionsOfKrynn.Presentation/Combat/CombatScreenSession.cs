using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatScreenSession
{
    private readonly Party party;
    private readonly EclEncounterState encounter;
    private readonly IEclCreatureCatalog catalog;
    private readonly IRandom random;
    private CombatEncounterResult? result;

    public CombatScreenSession(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog catalog,
        IRandom random)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        this.encounter =
            encounter ??
            throw new ArgumentNullException(nameof(encounter));
        this.catalog =
            catalog ??
            throw new ArgumentNullException(nameof(catalog));
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
    }

    public bool Completed => result is not null;

    public bool ReturnRequested { get; private set; }

    public CombatEncounterResult? Result => result;

    public CombatOutcome? Outcome => result?.Outcome.Outcome;

    public int EnemyCount => encounter.CreatureCount;

    public void Activate()
    {
        if (result is null)
        {
            result = RunEncounter();
            return;
        }

        ReturnRequested = true;
    }

    private CombatEncounterResult RunEncounter()
    {
        var partyCombatants = party.Members
            .Select((member, index) => new CombatantState(
                member,
                CombatSide.Player,
                new(1, 1 + index),
                isPartyMember: true))
            .ToArray();
        var combatants = new EclCombatEncounterFactory(catalog)
            .CreateCombatants(
                encounter,
                partyCombatants,
                index => new(
                    3 + index % 47,
                    1 + index / 47));
        foreach (var combatant in combatants)
        {
            combatant.SetPrimaryWeapon(
                combatant.IsPartyMember
                    ? new(2, 1, 8)
                    : new(2, 1, 4));
        }

        var combat = new CombatSession(
            combatants,
            random,
            roundLimit: 15,
            arenaMap: new CombatArenaState());
        return new CombatEncounterCoordinator(
            new CombatAttackCommand(random)).Run(
                combat,
                new(
                    MaximumRounds: combat.RoundLimit,
                    SurpriseMask: encounter.SurpriseMask));
    }
}
