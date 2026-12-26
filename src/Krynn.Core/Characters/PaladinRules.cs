using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Characters;

/// <summary>A Paladin's Lay on Hands (DKK viewchar.pas:CanHeal, 1179-1185, and PaladinLayOnHands, 1200-1218).</summary>
// DECIDED (user, 2026-12-24): DKK's behavior for CoK (docs/krynn/dkk/compare/viewchar.md VC-1). CoK's source has stubs
// (viewchar.pas:1155-1191: CanHeal returns False and PaladinLayOnHands is empty).
public static class PaladinRules
{
    /// <summary>The effect that marks a Paladin as having laid on hands.</summary>
    public const byte LaidOnHandsEffect = 109;

    /// <summary>How long it lasts: a day.</summary>
    public const ushort LaidOnHandsMinutes = 1440;

    /// <summary>A Paladin, okay, out of combat, who has not laid on hands today.</summary>
    public static bool CanLayOnHands(CharacterClass characterClass, CreatureStatus status, bool inCombat, bool laidOnHandsToday) =>
        characterClass == CharacterClass.Paladin && !inCombat && status == CreatureStatus.Okay && !laidOnHandsToday;

    /// <summary>Twice the Paladin's level, as a Byte.</summary>
    public static byte LayOnHandsHitPoints(int paladinLevel) => unchecked((byte)(paladinLevel * 2));
}
