namespace ModernGoldBox.Presentation;

/// <summary>
/// combatst.pas:CombatStart, line 831:
/// <c>displayString(0, 24, LightGreen, Black, 'A battle begins...')</c>.
/// Border.DrawCombatFrame clears rows 0-23 only (border.pas, line 196),
/// so the line stays on row 24 under the combat screen until row 24 is
/// next written: the first command menu (combat.pas:354), a computer
/// creature's turn (combatai.pas:73, ClearBottomLine) or a bottom-line
/// message. Pool of Radiance shows the same line (OVL10.PAS:970).
/// </summary>
public sealed class CombatOpeningLine
{
    public const string Text = "A battle begins...";

    /// <summary>LightGreen.</summary>
    public const byte Color = 10;

    /// <summary>True from <see cref="Begin"/> until row 24 is next written.</summary>
    public bool Visible { get; private set; }

    /// <summary>CombatStart has printed the line.</summary>
    public void Begin() => Visible = true;

    /// <summary>Row 24 has been written over; the line is gone for good.</summary>
    public void Overwritten() => Visible = false;
}
