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
                session.Memory.WriteWord(
                    KrynnZone1Registers.MonstersDefined,
                    checked((ushort)state.CreatureCount));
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
                ClearEncounterRegisters(session.Memory);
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
                session.Memory.WriteWord(
                    KrynnZone1Registers.CombatResult,
                    SourceCombatResult(
                        response.CombatOutcome.Value));
                ClearEncounterRegisters(session.Memory);

                state.Clear();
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
            KrynnZone1Registers.MonstersDefined,
            checked((ushort)state.CreatureCount));
        memory.WriteWord(
            KrynnZone1Registers.SurpriseMask,
            state.SurpriseMask);
    }

    private static void ClearEncounterRegisters(
        GbvmMemory memory)
    {
        memory.WriteWord(
            KrynnZone1Registers.EncounterDistance,
            0);
        memory.WriteWord(
            KrynnZone1Registers.MonstersDefined,
            0);
        memory.WriteWord(
            KrynnZone1Registers.SurpriseMask,
            0);
    }

    private static ushort SourceCombatResult(
        CombatOutcome outcome) =>
        outcome switch
        {
            CombatOutcome.PlayerVictory => 0,
            CombatOutcome.PlayerDefeat => 0x80,
            _ => 0x81,
        };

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
