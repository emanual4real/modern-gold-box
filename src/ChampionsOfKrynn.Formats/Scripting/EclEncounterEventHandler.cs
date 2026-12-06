using ChampionsOfKrynn.Formats.Maps;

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
                return null;
            case EclEventKind.Approach:
                state.Approach();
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
