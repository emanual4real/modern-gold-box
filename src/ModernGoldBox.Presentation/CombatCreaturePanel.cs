using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>charhlp.pas:CombatPrintCreatureInfo (DKK 1620-1660): the panel on the right about one creature of a fight.</summary>
public static class CombatCreaturePanel
{
    private const byte Black = 0;
    private const byte LightGreen = 10;
    private const byte White = 15;
    private const int WeaponWidth = 16;

    /// <summary>The creature's name, hit points, armor class, readied weapon and state.</summary>
    /// <param name="weapon">The readied weapon's name, or null; cut to 16 characters.</param>
    /// <param name="state">What holds the creature (a status, helpless, casting), or null.</param>
    public static void Print(IndexedCanvas canvas, CanvasText text, PartyRosterPanel panel, IPartyMember member, string? weapon, string? state)
    {
        CanvasText.ClearRect(canvas, 23, 1, 38, 21);
        panel.DisplayCreatureName(canvas, member, 23, 1, false, InterfaceState.InCombat);
        text.DisplayString(canvas, 23, 3, LightGreen, Black, "hitpoints");
        panel.PrintHitPoints(canvas, member, 33, 3, false, false);
        text.DisplayString(canvas, 23, 5, LightGreen, Black, "AC");
        panel.PrintArmorClass(canvas, member, 26, 5);
        var row = 6;
        if (weapon is not null)
        {
            text.DisplayString(canvas, 23, 7, LightGreen, Black, weapon.Length > WeaponWidth ? weapon[..WeaponWidth] : weapon);
            row = 8;
        }
        if (state is not null)
        {
            text.DisplayString(canvas, 23, row + 1, White, Black, state);
        }
    }
}
