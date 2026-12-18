namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The arguments of one ENCOUNTER MENU command as eclvm.pas:EclEncounter
/// (lines 1261-1268) keeps them.
/// </summary>
public sealed record EclEncounterMenuSetup(
    byte SpriteId,
    ushort WantedDistance,
    byte PictureId,
    ushort ResultAddress,
    IReadOnlyList<byte> Reactions,
    IReadOnlyList<string> Messages,
    byte PartyFleeMovement,
    byte MonsterFleeMovement)
{
    /// <summary>
    /// Reads the event <see cref="EclVirtualMachine"/> emits for opcode $29.
    /// The sprite, picture, reactions and flee movements are Byte variables
    /// in the source (eclvm.pas, lines 1237-1242; gdvars.pas, lines 662 and
    /// 664), so GetEclVar's word is truncated as the unchecked ({$R-})
    /// assignment does. The wanted distance is the zone-1 word distReq
    /// (line 1262).
    /// </summary>
    public static EclEncounterMenuSetup FromEvent(EclEvent eclEvent)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        if (eclEvent.Kind != EclEventKind.EncounterMenu ||
            eclEvent.Values is not { Count: 10 } values ||
            eclEvent.Options is not { Count: 3 } messages ||
            eclEvent.DestinationAddress is not { } address)
        {
            throw new ArgumentException(
                "The event is not a decoded ENCOUNTER MENU.",
                nameof(eclEvent));
        }

        return new(
            unchecked((byte)values[0]),
            values[1],
            unchecked((byte)values[2]),
            address,
            values.Skip(3).Take(5)
                .Select(value => unchecked((byte)value))
                .ToArray(),
            messages,
            unchecked((byte)values[8]),
            unchecked((byte)values[9]));
    }
}

/// <summary>
/// What one answer to the encounter menu does (eclvm.pas:EclEncounter,
/// lines 1316-1410).
/// </summary>
/// <param name="Result">
/// The value written to the result address, or null when none is written.
/// </param>
/// <param name="Repeat">
/// True when the menu is shown again (the source's waited flag).
/// </param>
/// <param name="Distance">The monster distance afterwards.</param>
/// <param name="Message">
/// "Both sides wait." or "The monsters flee.", shown in a cleared message
/// window, or null.
/// </param>
/// <param name="RedisplayMonster">
/// True when the monster is drawn again at the new distance
/// (EclMenu.DisplayMonster).
/// </param>
public sealed record EclEncounterMenuStep(
    ushort? Result,
    bool Repeat,
    ushort Distance,
    string? Message,
    bool RedisplayMonster);

/// <summary>
/// The deterministic rules of ENCOUNTER MENU, opcode $29
/// (eclvm.pas:EclEncounter, lines 1235-1416).
/// </summary>
public static class EclEncounterMenu
{
    public const ushort MonstersFlee = 0;
    public const ushort Combat = 1;
    public const ushort PartyFlees = 2;
    public const ushort Parlay = 3;

    public const string BothSidesWait = "Both sides wait.";
    public const string MonstersFleeMessage = "The monsters flee.";

    public const int CombatSelection = 0;
    public const int WaitSelection = 1;
    public const int FleeSelection = 2;
    public const int AdvanceSelection = 3;
    public const int ParlaySelection = 4;

    /// <summary>
    /// The starting distance: the wanted distance, or the open distance
    /// ahead (EclMenu.MaxMonsterDist) when that is smaller (lines 1269-1271).
    /// </summary>
    public static ushort StartingDistance(
        ushort wantedDistance,
        byte maximumOpenDistance) =>
        Math.Min(wantedDistance, maximumOpenDistance);

    /// <summary>
    /// True when the fourth entry is PARLAY rather than ADVANCE: at
    /// distance 0, or outside the 3D view (lines 1310-1313).
    /// </summary>
    public static bool ShowsParlay(ushort distance, bool view3d) =>
        distance == 0 || !view3d;

    /// <summary>The menu shown (lines 1310-1313).</summary>
    public static string Menu(ushort distance, bool view3d) =>
        ShowsParlay(distance, view3d)
            ? "~COMBAT ~WAIT ~FLEE ~PARLAY"
            : "~COMBAT ~WAIT ~FLEE ~ADVANCE";

    /// <summary>The menu's entries without their '~' marks.</summary>
    public static IReadOnlyList<string> MenuOptions(
        ushort distance,
        bool view3d) =>
        Menu(distance, view3d)
            .Split(' ')
            .Select(option => option.TrimStart('~'))
            .ToArray();

    /// <summary>
    /// The message window after one pass's display in the 3D view (lines
    /// 1276-1309): with a message for the distance it shows that message;
    /// with none (clearW false, an empty string drawn) it keeps what it
    /// showed. Outside the 3D view the message is typed over the window
    /// (ChampionsOfKrynn.Presentation's EclEncounterMessageWindow).
    /// </summary>
    public static string WindowText(
        string message,
        string previous)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(previous);
        return message.Length == 0 ? previous : message;
    }

    /// <summary>
    /// The message for the distance: the one for that distance, else the
    /// next non-empty one, wrapping round (lines 1280-1307). Empty when all
    /// three are empty, which also stops the message window clearing
    /// (line 1308).
    /// </summary>
    public static string SelectMessage(
        ushort distance,
        IReadOnlyList<string> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (messages.Count != 3)
        {
            throw new ArgumentException(
                "ENCOUNTER MENU has three messages.",
                nameof(messages));
        }

        // SOURCE DEFECT: eclvm.pas:EclEncounter, lines 1280-1307 have no
        // case for a distance above 2, which would show msg uninitialized
        // (first pass) or left from the previous pass. The distance starts
        // at most 2 (eclmenu.pas:MaxMonsterDist, lines 343-368) and only
        // falls, so it cannot happen; C# has no uninitialized string to
        // show, so the port rejects it.
        ArgumentOutOfRangeException.ThrowIfGreaterThan(distance, (ushort)2);
        for (var step = 0; step < 3; step++)
        {
            var message = messages[(distance + step) % 3];
            if (message.Length != 0)
            {
                return message;
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Maps the menu's answer to the reaction index: the fourth entry
    /// answers 4 (Parlay) when PARLAY is shown (line 1315). Other answers
    /// pass through.
    /// </summary>
    public static int NormalizeSelection(
        int selection,
        ushort distance,
        bool view3d) =>
        ShowsParlay(distance, view3d) && selection == AdvanceSelection
            ? ParlaySelection
            : selection;

    /// <summary>
    /// Applies one answer (lines 1316-1410).
    /// </summary>
    /// <param name="setup">The command's arguments.</param>
    /// <param name="selection">The normalized answer.</param>
    /// <param name="distance">The current monster distance.</param>
    /// <param name="fastestMovement">EclMenu.MoveExtremes maximum.</param>
    /// <param name="slowestMovement">EclMenu.MoveExtremes minimum.</param>
    public static EclEncounterMenuStep Resolve(
        EclEncounterMenuSetup setup,
        int selection,
        ushort distance,
        byte fastestMovement,
        byte slowestMovement)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (setup.Reactions.Count != 5)
        {
            throw new ArgumentException(
                "ENCOUNTER MENU has five reactions.",
                nameof(setup));
        }

        // Line 1316 reads resp[sel] from resp: array[0..4] (line 1238).
        // MenuHorizontalCharacterSelect would answer 255 for a key that is
        // no hotkey (eclmenu.pas, lines 959-965), but MenuHorizontal only
        // returns a menu hotkey, an extended key (which
        // MenuHorizontalCharacterSelect loops on, lines 950-955), or
        // keys the loop rejects (menucore.pas, lines 245-422; its timer
        // answer, timerCh, is set only around the title menu,
        // fixmain.pas, lines 101-104 and 144-147). ENCOUNTER's hotkeys are
        // distinct and Enter alone is refused (enterOk False, line 1314),
        // so sel is always 0-4 and the read stays in range. An answer
        // outside 0-4 is therefore a caller error; the port ends the menu
        // without a result for it, as for a reaction above 4.
        if (selection is < 0 or > ParlaySelection)
        {
            return new(null, false, distance, null, false);
        }

        return setup.Reactions[selection] switch
        {
            0 => new(
                selection == FleeSelection &&
                slowestMovement >= setup.PartyFleeMovement
                    ? PartyFlees
                    : Combat,
                false,
                distance,
                null,
                false),
            1 => selection switch
            {
                CombatSelection => Write(Combat, distance),
                WaitSelection => new(
                    null,
                    true,
                    distance,
                    BothSidesWait,
                    false),
                FleeSelection => Write(PartyFlees, distance),
                AdvanceSelection => ApproachOrWait(distance),
                _ => ApproachOrParlay(distance),
            },
            2 => selection == CombatSelection &&
                setup.MonsterFleeMovement <= fastestMovement
                    ? Write(Combat, distance)
                    : new(
                        MonstersFlee,
                        false,
                        distance,
                        MonstersFleeMessage,
                        false),
            3 => selection switch
            {
                CombatSelection => Write(Combat, distance),
                WaitSelection or AdvanceSelection =>
                    ApproachOrWait(distance),
                FleeSelection => Write(PartyFlees, distance),
                _ => ApproachOrParlay(distance),
            },
            4 => selection switch
            {
                CombatSelection => Write(Combat, distance),
                FleeSelection => Write(PartyFlees, distance),
                _ => ApproachOrParlay(distance),
            },
            // Lines 1317-1410: a reaction above 4 matches no case, so
            // nothing is written and the menu ends.
            _ => new(null, false, distance, null, false),
        };
    }

    private static EclEncounterMenuStep Write(
        ushort result,
        ushort distance) =>
        new(result, false, distance, null, false);

    // Lines 1334-1342 and 1375-1384: one step closer, or "Both sides
    // wait." at distance 0; either way the menu repeats.
    private static EclEncounterMenuStep ApproachOrWait(ushort distance) =>
        distance != 0
            ? new(null, true, (ushort)(distance - 1), null, true)
            : new(null, true, distance, BothSidesWait, false);

    // Lines 1344-1351, 1386-1394 and 1399-1406: parlay at distance 0,
    // otherwise one step closer and the menu repeats.
    private static EclEncounterMenuStep ApproachOrParlay(ushort distance) =>
        distance == 0
            ? new(Parlay, false, distance, null, false)
            : new(null, true, (ushort)(distance - 1), null, true);
}

/// <summary>
/// One running encounter menu: its arguments, the party's movement extremes
/// taken before it starts (eclvm.pas:EclEncounter, line 1258) and the
/// monster distance, which each approach lowers.
/// </summary>
public sealed class EclEncounterMenuState
{
    public EclEncounterMenuState(
        EclEncounterMenuSetup setup,
        ushort distance,
        bool view3d,
        byte fastestMovement,
        byte slowestMovement)
    {
        Setup = setup ?? throw new ArgumentNullException(nameof(setup));
        Distance = distance;
        View3D = view3d;
        FastestMovement = fastestMovement;
        SlowestMovement = slowestMovement;
    }

    public EclEncounterMenuSetup Setup { get; }
    public ushort Distance { get; private set; }
    public bool View3D { get; }
    public byte FastestMovement { get; }
    public byte SlowestMovement { get; }

    /// <summary>The menu entries for this pass (lines 1310-1313).</summary>
    public IReadOnlyList<string> Options =>
        EclEncounterMenu.MenuOptions(Distance, View3D);

    /// <summary>This pass's message (lines 1280-1307).</summary>
    public string Message =>
        EclEncounterMenu.SelectMessage(Distance, Setup.Messages);

    /// <summary>
    /// Answers this pass with the menu's answer (the hotkey's place,
    /// 0-4), and moves to the next distance when the monsters approach.
    /// </summary>
    public EclEncounterMenuStep Answer(int selection)
    {
        var step = EclEncounterMenu.Resolve(
            Setup,
            EclEncounterMenu.NormalizeSelection(selection, Distance, View3D),
            Distance,
            FastestMovement,
            SlowestMovement);
        Distance = step.Distance;
        return step;
    }
}
