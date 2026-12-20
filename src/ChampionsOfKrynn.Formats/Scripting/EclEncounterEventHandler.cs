using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclEncounterEventHandler : IEclEventHandler
{
    private readonly IEclEventHandler? next;
    private readonly EclEncounterState state;
    private readonly ExplorationMapState? mapState;
    private readonly Func<bool> currentView3D;
    private readonly Party? party;

    public EclEncounterEventHandler(
        EclEncounterState state,
        bool view3d,
        ExplorationMapState? mapState = null,
        IEclEventHandler? next = null,
        Party? party = null)
        : this(state, () => view3d, mapState, next, party)
    {
    }

    /// <summary>
    /// A handler that reads the view at each event, so a script write to
    /// VIEW_3D that switches the interface (eclmenu.pas:655-662) applies
    /// to the encounter commands after it.
    /// </summary>
    public EclEncounterEventHandler(
        EclEncounterState state,
        Func<bool> view3d,
        ExplorationMapState? mapState = null,
        IEclEventHandler? next = null,
        Party? party = null)
    {
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        currentView3D = view3d ??
            throw new ArgumentNullException(nameof(view3d));
        this.mapState = mapState;
        this.next = next;
        this.party = party;
    }

    /// <summary>
    /// eclvm.pas:EclPicture, line 367: whether picture 255 may redraw the
    /// view, which needs previousLocationType not VIEW_3D or
    /// interfaceState VIEW_3D. Without one, it always may.
    /// </summary>
    public Func<bool>? PictureViewRedrawAllowed { get; set; }

    /// <summary>
    /// The ENCOUNTER MENU waiting for an answer, or null.
    /// </summary>
    public EclEncounterMenuState? ActiveMenu { get; private set; }

    /// <summary>The monster sprite and close-up (eclmenu.pas:DisplayMonster).</summary>
    public EclMonsterDisplay MonsterDisplay { get; } = new();

    /// <summary>
    /// A script stopped (EXIT or NEW ECL), clearing the monster flags.
    /// </summary>
    public void ScriptStopped(EclSession session) =>
        MonsterDisplay.ScriptStopped();

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        switch (eclEvent.Kind)
        {
            case EclEventKind.LoadMonster:
                var load = RequireByteValues(eclEvent, 3);
                state.LoadMonster(
                    load[0],
                    load[1],
                    load[2],
                    // zone0^.dungeonLevel, byte offset $3E8 (eclvm.pas:258).
                    session.Memory.ReadWord(checked((ushort)(
                        GbvmMemory.Zone0Base + 0x3E8 / 2))));
                return null;
            case EclEventKind.SetupMonster:
                var setup = RequireByteValues(eclEvent, 3);
                state.SetupMonster(
                    setup[0],
                    setup[1],
                    setup[2],
                    mapState,
                    currentView3D());
                SynchronizeEncounter(session.Memory);
                // eclvm.pas:EclSetupMonster, line 223.
                DisplayMonster(session, inEncounterMenu: false);
                return null;
            case EclEventKind.Approach:
                var approached = state.Approach();
                SynchronizeEncounter(session.Memory);
                if (approached)
                {
                    // eclvm.pas:EclApproach, line 333.
                    DisplayMonster(session, inEncounterMenu: false);
                }
                return null;
            case EclEventKind.Picture:
                // eclvm.pas:EclPicture, lines 349-376: the monster flags;
                // the picture itself is drawn further down the chain.
                if (eclEvent.Value is { } picture && picture <= byte.MaxValue)
                {
                    var redrawAllowed =
                        PictureViewRedrawAllowed?.Invoke() ?? true;
                    MonsterDisplay.Picture((byte)picture, redrawAllowed);
                    if (picture == 255 && !redrawAllowed)
                    {
                        // Line 367: back in another interface from the 3D
                        // view, picture 255 draws nothing.
                        return null;
                    }
                }
                return next?.Handle(eclEvent, session);
            case EclEventKind.SpriteOff:
                MonsterDisplay.SpriteOff();
                return null;
            case EclEventKind.ClearMonsters:
                state.Clear();
                return null;
            case EclEventKind.EncounterMenu:
                BeginMenu(eclEvent, session);
                return next?.Handle(eclEvent, session) ??
                    throw new InvalidOperationException(
                        "No ECL event handler is configured for EncounterMenu.");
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
                // Before the next handler, which stops the script here to
                // run the fight.
                PrepareCombatDistance(session);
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

    /// <summary>
    /// eclvm.pas:EclCombat, lines 976-978: a fight starts at the zone's
    /// monster distance, shortened to the open distance ahead. The zone word
    /// is read, so a distance kept across CLEAR MONSTERS (lines 693-710) or
    /// written by the script applies.
    /// </summary>
    private void PrepareCombatDistance(EclSession session)
    {
        // Line 920: COMBAT without monsters or a duel is no fight.
        if (state.CreatureCount == 0 && !state.Duel)
        {
            return;
        }
        var distance = session.Memory.ReadWord(
            KrynnZone1Registers.EncounterDistance);
        if (!currentView3D())
        {
            // eclmenu.pas:MaxMonsterDist, lines 351-353: outside the 3D
            // view it also stores 2 in the zone word.
            distance = 2;
        }
        else if (mapState is not null)
        {
            distance = Math.Min(
                distance,
                (ushort)mapState.MaximumOpenDistance());
        }
        // PORT DEFECT: monsterDist is a Word; this state keeps a Byte.
        state.SetDistance((byte)Math.Min(distance, (ushort)byte.MaxValue));
        session.Memory.WriteWord(
            KrynnZone1Registers.EncounterDistance,
            state.Distance);
    }

    /// <summary>
    /// ENCOUNTER MENU's setup (eclvm.pas:EclEncounter, lines 1255-1272).
    /// </summary>
    private void BeginMenu(
        EclEvent eclEvent,
        EclSession session)
    {
        var setup = EclEncounterMenuSetup.FromEvent(eclEvent);
        // Line 1258, before the arguments are read.
        var (fastest, slowest) = (party ??
            throw new InvalidOperationException(
                "ENCOUNTER MENU requires the party.")).MovementExtremes();
        // Line 1262.
        session.Memory.WriteWord(
            KrynnZone1Registers.EncounterDistanceRequest,
            setup.WantedDistance);
        // eclmenu.pas:MaxMonsterDist, lines 343-368: 2 outside the 3D view.
        var open = currentView3D()
            ? mapState?.MaximumOpenDistance() ??
                throw new InvalidOperationException(
                    "A 3D encounter menu requires map state.")
            : (byte)2;
        state.BeginMenu(
            setup.SpriteId,
            setup.WantedDistance,
            setup.PictureId,
            open);
        // Lines 1269-1271.
        session.Memory.WriteWord(
            KrynnZone1Registers.EncounterDistance,
            state.Distance);
        // Line 1255 sets inEncounterMenu, which DisplayMonster reads
        // (eclmenu.pas, line 412); the port passes it to each call.
        // Line 1256 clears bottomClear, which the main menu reads
        // (explore.pas, lines 464-467); ExplorationEclEventHandler keeps it,
        // as this handler passes the menu on to it. Line 1257 turns
        // slow text on; the exploration window always reveals text at the
        // slow-text rate.
        ActiveMenu = new(
            setup,
            state.Distance,
            currentView3D(),
            fastest,
            slowest);
        // Line 1272.
        DisplayMonster(session, inEncounterMenu: true);
    }

    /// <summary>
    /// Answers the active menu (eclvm.pas:EclEncounter, lines 1316-1410).
    /// An approach lowers the zone's monster distance (lines 1337, 1348,
    /// 1378, 1390 and 1403). When the menu ends it is no longer active and
    /// <see cref="EclEncounterMenuStep.Result"/> is the value for the
    /// result address, which the caller resumes the script with.
    /// </summary>
    public EclEncounterMenuStep AnswerMenu(
        EclSession session,
        int selection)
    {
        ArgumentNullException.ThrowIfNull(session);
        var menu = ActiveMenu ??
            throw new InvalidOperationException(
                "No ENCOUNTER MENU is waiting for an answer.");
        var step = menu.Answer(selection);
        while (state.Distance > step.Distance)
        {
            state.Approach();
        }
        session.Memory.WriteWord(
            KrynnZone1Registers.EncounterDistance,
            step.Distance);
        if (step.RedisplayMonster)
        {
            // Lines 1338, 1349, 1379, 1391 and 1404.
            DisplayMonster(session, inEncounterMenu: true);
        }
        if (!step.Repeat)
        {
            // Lines 1412-1414: ClearBottomLine (the menu row) and the
            // flags. With no ActiveMenu the host draws nothing on row 24,
            // and each frame starts from a cleared screen.
            ActiveMenu = null;
        }
        return step;
    }

    private void DisplayMonster(
        EclSession session,
        bool inEncounterMenu) =>
        MonsterDisplay.Display(
            state.MonsterPicture,
            state.SetupPicture,
            state.Distance,
            currentView3D(),
            inEncounterMenu,
            session.Memory.ReadWord(KrynnZone1Registers.PictureLoading));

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
        // eclvm.pas:EclCombat, lines 999-1005.
        MonsterDisplay.CombatCompleted();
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
        // eclvm.pas:EclCombat, lines 999-1005.
        MonsterDisplay.CombatCompleted();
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
