using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclScriptCoordinator
{
    private readonly EclVirtualMachine virtualMachine;
    private readonly GameClock clock;
    private readonly IEclEventHandler? eventHandler;

    public EclScriptCoordinator(
        EclVirtualMachine virtualMachine,
        GameClock clock,
        IEclEventHandler? eventHandler = null)
    {
        this.virtualMachine = virtualMachine ??
            throw new ArgumentNullException(nameof(virtualMachine));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.eventHandler = eventHandler;
    }

    public EclExecutionResult ExecuteNext(EclSession session)
    {
        var result = virtualMachine.Execute(session);
        Apply(result, session);
        return result;
    }

    public EclCoordinatorResult Run(
        EclSession session,
        int maximumInstructions = 10_000)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (maximumInstructions <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumInstructions),
                "The instruction limit must be positive.");
        }

        var execution = new List<EclExecutionResult>(Math.Min(
            maximumInstructions,
            1_024));
        for (var index = 0; index < maximumInstructions; index++)
        {
            if (session.State.Stopped)
            {
                return new(index, true, execution);
            }

            execution.Add(ExecuteNext(session));
        }

        throw new InvalidOperationException(
            $"ECL script exceeded the {maximumInstructions}-instruction limit.");
    }

    private void Apply(
        EclExecutionResult result,
        EclSession session)
    {
        if (result is
            {
                ClockAmount: { } amount,
                ClockUnit: { } unit
            })
        {
            clock.Advance(unit, amount);
        }

        if (result.Event is not null)
        {
            if (eventHandler is null)
            {
                throw new InvalidOperationException(
                    $"No ECL event handler is configured for {result.Event.Kind}.");
            }

            var response = eventHandler.Handle(result.Event, session);
            ApplyResponse(result.Event, response, session);
        }
    }

    private static void ApplyResponse(
        EclEvent eclEvent,
        EclEventResponse? response,
        EclSession session)
    {
        if (eclEvent.Kind is not
            (EclEventKind.InputNumber or
             EclEventKind.InputString or
             EclEventKind.VerticalMenu or
             EclEventKind.HorizontalMenu))
        {
            if (response is not null)
            {
                throw new InvalidOperationException(
                    $"ECL event {eclEvent.Kind} does not accept a response.");
            }

            return;
        }

        if (eclEvent.DestinationAddress is not { } destination)
        {
            throw new InvalidOperationException(
                $"ECL event {eclEvent.Kind} lacks a destination address.");
        }

        if (response is null)
        {
            throw new InvalidOperationException(
                $"ECL event {eclEvent.Kind} requires a response.");
        }

        if (eclEvent.Kind is
            EclEventKind.InputNumber or
            EclEventKind.VerticalMenu or
            EclEventKind.HorizontalMenu)
        {
            if (response.Number is not { } number)
            {
                throw new InvalidOperationException(
                    $"ECL event {eclEvent.Kind} requires a number response.");
            }

            session.Memory.WriteWord(destination, number);
            return;
        }

        if (response.Text is not { } text)
        {
            throw new InvalidOperationException(
                "ECL string input requires a text response.");
        }

        if (text.Length == 0)
        {
            text = " ";
        }

        if (eclEvent.MaximumLength is { } maximum &&
            text.Length > maximum)
        {
            throw new InvalidOperationException(
                $"ECL string input exceeds the {maximum}-character limit.");
        }

        session.Memory.WriteString(destination, text);
    }
}
