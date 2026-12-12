using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclEncounterEventHandler : IEclEventHandler
{
    private readonly IEclEventHandler? next;
    private readonly EclEncounterState state;
    private readonly ExplorationMapState? mapState;
    private readonly bool view3d;

    public EclEncounterEventHandler(
        EclEncounterState state,
        bool view3d,
        ExplorationMapState? mapState = null,
        IEclEventHandler? next = null)
    {
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        this.view3d = view3d;
        this.mapState = mapState;
        this.next = next;
    }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        switch (eclEvent.Kind)
        {
            case EclEventKind.LoadMonster:
                var load = RequireByteValues(eclEvent, 3);
                state.LoadMonster(load[0], load[1], load[2]);
                return null;
            case EclEventKind.SetupMonster:
                var setup = RequireByteValues(eclEvent, 3);
                state.SetupMonster(
                    setup[0],
                    setup[1],
                    setup[2],
                    mapState,
                    view3d);
                SynchronizeEncounter(session.Memory);
                return null;
            case EclEventKind.Approach:
                state.Approach();
                SynchronizeEncounter(session.Memory);
                return null;
            case EclEventKind.ClearMonsters:
                state.Clear();
                return null;
            case EclEventKind.Surprise:
                if (eclEvent.Value is not { } surprise ||
                    surprise > byte.MaxValue)
                {
                    throw new InvalidOperationException(
                        "ECL surprise result is not a byte.");
                }

                state.SetSurpriseMask((byte)surprise);
                session.Memory.WriteWord(
                    KrynnZone1Registers.SurpriseMask,
                    surprise);
                return null;
            case EclEventKind.Combat:
                var response = next?.Handle(eclEvent, session) ??
                    throw new InvalidOperationException(
                        "No ECL event handler is configured for Combat.");
                if (response.CombatOutcome is null)
                {
                    throw new InvalidOperationException(
                        "ECL combat requires a combat outcome response.");
                }
                CompleteCombat(session, response);
                return response;
            default:
                if (next is null)
                {
                    throw new InvalidOperationException(
                        $"No ECL event handler is configured for {eclEvent.Kind}.");
                }
                return next.Handle(eclEvent, session);
        }
    }

    private void SynchronizeEncounter(GbvmMemory memory)
    {
        memory.WriteWord(
            KrynnZone1Registers.EncounterDistance,
            state.Distance);
        memory.WriteWord(
            KrynnZone1Registers.SurpriseMask,
            state.SurpriseMask);
    }

    /// <summary>
    /// Starts a shop that COMBAT runs: clears the zone's shop request
    /// (eclvm.pas:EclCombat, line 922) and returns its price level
    /// (shop.pas, zone1^.priceLevel).
    /// </summary>
    public ushort BeginShop(EclSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Memory.WriteWord(KrynnZone1Registers.EnterShop, 0);
        return session.Memory.ReadWord(KrynnZone1Registers.PriceLevel);
    }

    /// <summary>
    /// Starts a temple that COMBAT runs: clears the zone's temple request
    /// (eclvm.pas:EclCombat, line 939).
    /// </summary>
    public void BeginTemple(EclSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Memory.WriteWord(KrynnZone1Registers.EnterTemple, 0);
    }

    /// <summary>
    /// Finishes a shop or temple that COMBAT ran (eclvm.pas:EclCombat,
    /// lines 997-1000): only the search bit of the search flags is kept.
    /// No post-combat settlement runs, so the combat result, defeated count
    /// and post-combat flags are left alone, and the encounter is not
    /// cleared.
    /// </summary>
    public void CompleteService(EclSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Memory.WriteWord(
            KrynnZone1Registers.SearchFlags,
            (ushort)(session.Memory.ReadWord(KrynnZone1Registers.SearchFlags) & 1));
    }

    public void CompleteCombat(
        EclSession session,
        EclEventResponse response)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(response);
        if (response.SourceCombatResult is not (0 or 1 or 0x80 or 0x81))
        {
            throw new InvalidOperationException(
                "ECL combat requires a source post-combat result (0, 1, 128, or 129).");
        }
        if (response.MonstersDefeated is null)
        {
            throw new InvalidOperationException(
                "ECL combat requires the source count of defeated creatures.");
        }
        if (response.BankFlagRaised is null)
        {
            throw new InvalidOperationException(
                "ECL combat requires the source bank-flag cleanup result.");
        }
        session.Memory.WriteWord(
            KrynnZone1Registers.CombatResult,
            response.SourceCombatResult.Value);
        session.Memory.WriteWord(
            KrynnZone1Registers.MonstersDefeated,
            response.MonstersDefeated.Value);
        if (response.BankFlagRaised.Value)
        {
            session.Memory.WriteWord(
                checked((ushort)(GbvmMemory.Zone0Base + 0x3F0 / 2)), 1);
        }
        session.Memory.WriteWord(
            KrynnZone1Registers.SearchFlags,
            (ushort)(session.Memory.ReadWord(KrynnZone1Registers.SearchFlags) & 1));
        if (response.ResetPostCombatFlags)
        {
            session.Memory.WriteWord(KrynnZone1Registers.NoCombatItems, 0);
            session.Memory.WriteWord(KrynnZone1Registers.ReviveFlag, 0);
            session.Memory.WriteWord(KrynnZone1Registers.MonsterThac0Modifier, 0);
            session.Memory.WriteWord(KrynnZone1Registers.PartyThac0Modifier, 0);
            session.Memory.WriteWord(KrynnZone1Registers.PartyMovementModifier, 0);
            session.Memory.WriteWord(checked((ushort)(GbvmMemory.Zone0Base + 0x3EA / 2)), 0);
        }
        if (response.PartyDefeated)
        {
            session.Memory.WriteWord(KrynnZone1Registers.PartySize, 0);
        }
        state.Clear();
        state.SetDuel(false);
    }

    private static byte[] RequireByteValues(
        EclEvent eclEvent,
        int count)
    {
        if (eclEvent.Values is not { Count: var actual } ||
            actual != count)
        {
            throw new InvalidOperationException(
                $"ECL event {eclEvent.Kind} requires {count} values.");
        }

        return eclEvent.Values.Select(value =>
            value <= byte.MaxValue
                ? (byte)value
                : throw new InvalidOperationException(
                    $"ECL event {eclEvent.Kind} value {value} is not a byte."))
            .ToArray();
    }
}
