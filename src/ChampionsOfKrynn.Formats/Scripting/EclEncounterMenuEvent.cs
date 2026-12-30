using ModernGoldBox.Scripting;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>CoK's ENCOUNTER MENU event as the shared menu's arguments.</summary>
public static class EclEncounterMenuEvent
{
    /// <summary>
    /// Reads the event <see cref="EclVirtualMachine"/> emits for opcode $29.
    /// The sprite, picture, reactions and flee movements are Byte variables
    /// in the source (eclvm.pas, lines 1237-1242; gdvars.pas, lines 662 and
    /// 664), so GetEclVar's word is truncated as the unchecked ({$R-})
    /// assignment does. The wanted distance is the zone-1 word distReq
    /// (line 1262).
    /// </summary>
    public static EncounterMenuSetup FromEvent(EclEvent eclEvent)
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
