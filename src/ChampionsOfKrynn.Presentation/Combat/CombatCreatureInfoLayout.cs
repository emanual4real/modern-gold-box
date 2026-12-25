using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The combat side panel as charhlp.pas:606-641 CombatPrintCreatureInfo
/// prints it: ClearBox(23, 1, 38, 21), the name on row 1, "Hitpoints" and
/// PrintHitPoints on row 3, "AC" and PrintArmorClass on row 5, the readied
/// weapon's PrintItemString name wrapped in rows 7-9, then on the row after
/// next the status name of a creature out of play, "(Helpless)" or
/// "(Casting)".
/// </summary>
public static class CombatCreatureInfoLayout
{
    public const int Left = 23;
    public const int Top = 1;
    public const int Bottom = 21;
    public const byte White = 15;
    public const byte LightGreen = 10;
    public const byte Yellow = 14;

    /// <summary>gdconsts.pas:400-401 statusNames[0..8].</summary>
    private static readonly string[] StatusNames =
    [
        "Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying",
        "Dead", "Stoned", "Gone",
    ];

    private static readonly TextWindowLayout Layout = new();

    /// <param name="info">The creature as it stood when printed.</param>
    /// <param name="name">The creature's name.</param>
    /// <param name="weaponName">The readied weapon (equipped[0]) as
    /// PrintItemString names it, or null for none.</param>
    public static IReadOnlyList<CombatPanelLine> Build(
        CombatCreatureInfoSnapshot info,
        string name,
        string? weaponName)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(name);
        var lines = new List<CombatPanelLine>
        {
            // Line 615: PrintCreatureMessage(character, ' ', 1, False);
            // the blank message leaves row 2 empty.
            new(
                Left,
                Top,
                CombatMessagePanel.NameColor(
                    info.InPlay,
                    info.Side == CombatSide.Enemy,
                    info.ReadyToTrain),
                name),
            // Lines 617-618.
            new(Left, 3, LightGreen, "Hitpoints"),
            new(33, 3, HitPointColor(info.HitPoints, info.MaximumHitPoints), HitPointText(info.HitPoints)),
            // Lines 620-621.
            new(Left, 5, LightGreen, "AC"),
            new(26, 5, LightGreen, ArmorClassText(info.ArmorClass)),
        };
        // Line 622: curRow := 5.
        var cursorRow = 5;
        if (weaponName is not null)
        {
            // Lines 623-628: DisplayMessageWindow(23, 7, 38, 9) leaves
            // curRow on its last written row.
            var row = 7;
            foreach (var wrapped in Layout.Wrap(
                         weaponName,
                         CombatMessagePanel.Right - CombatMessagePanel.Left + 1))
            {
                if (row > 9)
                {
                    break;
                }
                lines.Add(new(Left, row++, LightGreen, wrapped));
            }
            cursorRow = Math.Max(7, row - 1);
        }
        // Lines 629-637: displayRow := curRow + 1, printed on the row
        // after it.
        if (StatusText(info) is { } status)
        {
            lines.Add(new(Left, cursorRow + 2, White, status));
            cursorRow++;
        }
        // DECIDED: user override (2026-12-21): an extra line, not in
        // charhlp.pas:629-637, below any status.
        if (info.Silenced && info.InPlay)
        {
            lines.Add(new(Left, cursorRow + 2, White, "(Silenced)"));
        }
        return lines;
    }

    /// <summary>
    /// charhlp.pas:585-604 PrintHitPoints colour: Yellow (14) below the
    /// maximum, LightGreen (10) at it.
    /// </summary>
    public static byte HitPointColor(byte hitPoints, byte maximum) =>
        hitPoints < maximum ? Yellow : LightGreen;

    /// <summary>PrintHitPoints: Uint8Str(hpCur).</summary>
    public static string HitPointText(byte hitPoints) =>
        hitPoints.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// charhlp.pas:573-583 PrintArmorClass: |acCur[0] - 60|, with a minus
    /// sign when the stored value is above 60.
    /// </summary>
    public static string ArmorClassText(int storedArmorClass)
    {
        var text = Math.Abs(storedArmorClass - 60)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        return storedArmorClass > 60 ? "-" + text : text;
    }

    /// <summary>
    /// Lines 630-637: a creature out of play shows its status name; in
    /// play, "(Helpless)" before "(Casting)"; otherwise nothing.
    /// </summary>
    public static string? StatusText(CombatCreatureInfoSnapshot info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (!info.InPlay)
        {
            return StatusName(info.Status);
        }
        if (info.Helpless)
        {
            return "(Helpless)";
        }
        return info.Casting ? "(Casting)" : null;
    }

    /// <summary>
    /// gdconsts.pas:400-401 statusNames, indexed by the status.
    /// SOURCE DEFECT: the table holds 0-8 only (String[12], 13 bytes each),
    /// so Removed (9) and Exploded (10) read past it. Inferred from the
    /// declaration order, not observed: the next typed constant is
    /// nameParts (String[20], 21 bytes each), so 9 lands on nameParts[1]
    /// "Battle Axe" and 10 on that entry's padding, an empty string.
    /// </summary>
    public static string StatusName(CreatureStatus status) =>
        (byte)status switch
        {
            < 9 and var index => StatusNames[index],
            9 => "Battle Axe",
            _ => string.Empty,
        };
}
