using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Exploration;

public static class LockedDoorPolicy
{
    public static DoorOptions GetOptions(
        Party party,
        byte barrierType,
        bool bashAllowed,
        bool pickAllowed,
        bool knockAllowed)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (barrierType is not (2 or 3))
        {
            throw new ArgumentOutOfRangeException(
                nameof(barrierType),
                barrierType,
                "Locked-door options require barrier type 2 or 3.");
        }

        return new(
            bashAllowed,
            pickAllowed && party.HasClass((int)CharacterClass.Thief),
            knockAllowed &&
                party.FindMemorizedSpell(new(SpellKind.Knock)) is not null);
    }

    /// <summary>The menu text when only Exit is left (explore.pas, lines 491 and 512).</summary>
    public const string ExitOnlyMenuText = " Exit";

    /// <summary>
    /// explore.pas:ResolveMovement, lines 482-490 and 503-511: 'Bash',
    /// ' Pick', ' Knock' for each open choice, then ' Exit'. With no Bash
    /// the text starts with a space, which MenuHorizontal draws.
    /// </summary>
    public static string MenuText(DoorOptions options)
    {
        var text = options.Bash ? "Bash" : string.Empty;
        if (options.Pick)
        {
            text += " Pick";
        }
        if (options.Knock)
        {
            text += " Knock";
        }
        return text + ExitOnlyMenuText;
    }
}
