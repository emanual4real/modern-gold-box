using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Core;
using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclScriptCoordinator
{
    private readonly EclVirtualMachine virtualMachine;
    private readonly GameClock clock;
    private readonly IEclEventHandler? eventHandler;
    private readonly ExplorationMapState? mapState;
    private readonly IGameTime? gameTime;
    private readonly Action<EclSession>? scriptStopped;
    private readonly Action<EclSession>? scriptExited;

    /// <param name="scriptStopped">
    /// Called when an instruction stops the script (EXIT or NEW ECL).
    /// </param>
    /// <param name="scriptExited">
    /// Called, before <paramref name="scriptStopped"/>, when EXIT ($00)
    /// stops the script.
    /// </param>
    public EclScriptCoordinator(
        EclVirtualMachine virtualMachine,
        GameClock clock,
        IEclEventHandler? eventHandler = null,
        ExplorationMapState? mapState = null,
        IGameTime? gameTime = null,
        Action<EclSession>? scriptStopped = null,
        Action<EclSession>? scriptExited = null)
    {
        this.scriptStopped = scriptStopped;
        this.scriptExited = scriptExited;
        this.virtualMachine = virtualMachine ??
            throw new ArgumentNullException(nameof(virtualMachine));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.eventHandler = eventHandler;
        this.mapState = mapState;
        this.gameTime = gameTime;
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

            var result = ExecuteNext(session);
            execution.Add(result);
            if (result.Stopped)
            {
                // eclvm.pas:EclExit, lines 59-62 (restore the saved
                // character) run before its flag resets, lines 63-64.
                if (result.Instruction.Opcode == 0x00)
                {
                    scriptExited?.Invoke(session);
                }

                scriptStopped?.Invoke(session);
            }
        }

        throw new InvalidOperationException(
            $"ECL script exceeded the {maximumInstructions}-instruction limit.");
    }

    public EclCoordinatorResult Resume(
        EclSession session,
        EclEvent eclEvent,
        EclEventResponse response,
        int maximumInstructions = 10_000)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(eclEvent);
        ArgumentNullException.ThrowIfNull(response);
        ApplyResponse(eclEvent, response, session);
        return Run(session, maximumInstructions);
    }

    public EclCoordinatorResult Continue(
        EclSession session,
        int maximumInstructions = 10_000)
    {
        ArgumentNullException.ThrowIfNull(session);
        return Run(session, maximumInstructions);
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
            // EclClock (eclvm.pas:1590-1599) stores the amount in a Byte,
            // keeping its low byte.
            var byteAmount = unchecked((byte)amount);
            if (gameTime is not null)
            {
                gameTime.AdvanceTime(byteAmount, unit);
            }
            else
            {
                // PORT DEFECT: without a game-time owner
                // (gametime.pas:195-210) only the clock advances: no year
                // aging, ornament steps or effect aging. Production
                // callers pass the camp session.
                clock.Advance(unit, byteAmount);
            }
        }

        if (result.Event is not null)
        {
            var handled = ApplyMapEvent(result.Event);
            if (eventHandler is null && !handled)
            {
                throw new InvalidOperationException(
                    $"No ECL event handler is configured for {result.Event.Kind}.");
            }

            if (eventHandler is not null)
            {
                var response = eventHandler.Handle(result.Event, session);
                ApplyResponse(result.Event, response, session);
            }
        }
    }

    private bool ApplyMapEvent(EclEvent eclEvent)
    {
        if (eclEvent.Kind is not
            (EclEventKind.MoveForward or
             EclEventKind.RefreshMap or
             EclEventKind.RefreshWall))
        {
            return false;
        }

        if (mapState is null)
        {
            return false;
        }

        switch (eclEvent.Kind)
        {
            case EclEventKind.MoveForward:
                mapState.MoveForward();
                break;
            case EclEventKind.RefreshMap:
                mapState.RefreshCell();
                break;
            case EclEventKind.RefreshWall:
                mapState.SetFacing(mapState.Facing);
                break;
        }

        return true;
    }

    private void ApplyResponse(
        EclEvent eclEvent,
        EclEventResponse? response,
        EclSession session)
    {
        if (eclEvent.Kind is not
            (EclEventKind.InputNumber or
             EclEventKind.InputString or
             EclEventKind.VerticalMenu or
             EclEventKind.HorizontalMenu or
             EclEventKind.EncounterMenu or
             EclEventKind.Parlay or
             EclEventKind.Combat or
             EclEventKind.FindItem or
             EclEventKind.FindSpecial))
        {
            if (response is not null)
            {
                throw new InvalidOperationException(
                    $"ECL event {eclEvent.Kind} does not accept a response.");
            }

            return;
        }

        if (eclEvent.Answered is { } answered)
        {
            answered(response?.Number ?? throw new InvalidOperationException(
                $"ECL event {eclEvent.Kind} requires a number response."));
            return;
        }

        if (eclEvent.Kind == EclEventKind.Combat)
        {
            // eclvm.pas:EclCombat, lines 920-952: a shop or temple run by
            // COMBAT settles no fight and has no outcome to apply.
            if (response?.ServiceCompleted == true)
            {
                return;
            }

            if (response is null ||
                response.CombatOutcome is null)
            {
                throw new InvalidOperationException(
                    "ECL combat requires a combat outcome response.");
            }

            if (response.PartyDefeated)
            {
                session.State.DefeatParty();
            }
            return;
        }

        if (eclEvent.Kind is
            EclEventKind.FindItem or
            EclEventKind.FindSpecial)
        {
            if (response?.Found is not { } found)
            {
                throw new InvalidOperationException(
                    $"ECL event {eclEvent.Kind} requires a found response.");
            }

            virtualMachine.SetComparisonResult(found);
            return;
        }

        if (eclEvent.Kind == EclEventKind.EncounterMenu)
        {
            // eclvm.pas:EclEncounter, lines 1316-1410: the menu writes its
            // outcome with WriteGbvm, or nothing when no case matches.
            if (response is null)
            {
                throw new InvalidOperationException(
                    "ECL encounter menu requires a response.");
            }
            if (response.Number is { } outcome)
            {
                session.Memory.WriteWord(
                    eclEvent.DestinationAddress ??
                        throw new InvalidOperationException(
                            "ECL encounter menu lacks a result address."),
                    outcome);
            }
            return;
        }

        if (eclEvent.Kind == EclEventKind.Parlay)
        {
            // eclvm.pas:EclParlay, lines 1433-1437: the menu's answer picks
            // the value WriteGbvm stores at argument 6's address.
            if (response?.Number is not { } selection)
            {
                throw new InvalidOperationException(
                    "ECL parlay requires a number response.");
            }
            session.Memory.WriteWord(
                eclEvent.DestinationAddress ??
                    throw new InvalidOperationException(
                        "ECL parlay lacks a result address."),
                EclParlayMenu.Value(
                    eclEvent.Values ??
                        throw new InvalidOperationException(
                            "ECL parlay lacks its values."),
                    selection));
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
