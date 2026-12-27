namespace ModernGoldBox.Core.Combat;

/// <summary>
/// Whether the computer casts spells for party members on quick fight (CoK <c>GDVars.magicEnabled</c>, DKK
/// <c>GDVars.magicOn</c>). The game holds one for as long as it runs and gives it to every fight, so the setting stays as
/// the player left it.
/// </summary>
// DECIDED (user, 2026-12-24, CS-6): DKK's rule for both games: only starting the program clears it (DKK gameinit.pas:235).
// CoK's source clears it at the start of each fight (CoK combatst.pas:832).
public sealed class QuickFightMagic
{
    public bool IsOn { get; set; }
}
