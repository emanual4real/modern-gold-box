namespace ModernGoldBox.Core.Characters;

/// <summary>
/// A Paladin's Lay on Hands (DKK viewchar.pas:CanHeal, 1179-1185, and PaladinLayOnHands, 1200-1218) and cure disease
/// (CanCure, 1190-1196, and PaladinCureDisease, 1222-1234).
/// </summary>
// DECIDED (user, 2026-12-24): DKK's behavior for CoK (docs/dev/krynn/dkk/compare/viewchar.md VC-1). CoK's source has stubs
// (viewchar.pas:1155-1191: CanHeal returns False and PaladinLayOnHands is empty).
public static class PaladinRules
{
    /// <summary>The effect that marks a Paladin of the Krynn games as having laid on hands.</summary>
    public const byte LaidOnHandsEffect = 109;

    /// <summary>How long it lasts: a day.</summary>
    public const ushort LaidOnHandsMinutes = 1440;

    /// <summary>A Paladin, okay, out of combat, who has not laid on hands today.</summary>
    public static bool CanLayOnHands(bool paladin, CreatureStatus status, bool inCombat, bool laidOnHandsToday) =>
        paladin && !inCombat && status == CreatureStatus.Okay && !laidOnHandsToday;

    /// <summary>The effect that marks one cure of a Paladin of the Krynn games as used, until it runs out.</summary>
    public const byte CureUsedEffect = 110;

    /// <summary>How long a used cure stays used: a week.</summary>
    public const ushort CureWaitMinutes = 7 * 1440;

    /// <summary>One cure, and one more for each 5 Paladin levels (DKK effhndlr.pas:1751).</summary>
    public static int CuresPerWeek(int paladinLevel) => (paladinLevel / 5) + 1;

    /// <summary>A Paladin, okay, out of combat, with a cure left this week.</summary>
    // DECIDED (user, 2026-12-29): in all three games a Paladin's cure works. DKK's PaladinCureDisease asks "Cure whom?"
    // and does nothing (viewchar.pas:1222-1234), and CoK's is empty (viewchar.pas:1178-1191). A used cure comes back a
    // week after it was used.
    public static bool CanCureDisease(bool paladin, int paladinLevel, CreatureStatus status, bool inCombat, int curesUsed) =>
        paladin && !inCombat && status == CreatureStatus.Okay && curesUsed < CuresPerWeek(paladinLevel);

    /// <summary>Twice the Paladin's level, as a Byte.</summary>
    public static byte LayOnHandsHitPoints(int paladinLevel) => unchecked((byte)(paladinLevel * 2));
}
