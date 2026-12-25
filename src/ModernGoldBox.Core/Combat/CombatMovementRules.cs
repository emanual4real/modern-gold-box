namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The end of DKK's RecalcMovement (charhlp.pas:798-808), after armor and load (<see cref="CarryingRules"/>).
/// </summary>
// DECIDED (user, 2026-12-24, CH-1, CH-2, CH-4): DKK's rule for both games. CoK (cbtacts.pas:242-256) added the party's modifier before
// haste and slowness, turned a movement below 1 or above 96 into 1, and kept haste and slowness out of the stored movement.
// The source's bytes wrap; the port stops at 0 and 255 (CH-2).
public static class CombatMovementRules
{
    /// <summary>The character's movement with its effects: doubled by haste, halved by slowness, doubled by magic boots, in that order.</summary>
    /// <param name="loaded">The movement armor and load leave.</param>
    public static byte WithEffects(byte loaded, bool hasted, bool slowed, bool magicBoots)
    {
        int movement = loaded;
        movement = hasted ? Capped(movement * 2) : movement;
        movement = slowed ? movement / 2 : movement;
        return magicBoots ? Capped(movement * 2) : (byte)movement;
    }

    /// <summary>The movement of a round, in half steps: the party's side adds the zone's modifier, and the sum doubles.</summary>
    /// <param name="partyModifier">zone1^.modPartyMove. A byte above 127 is a penalty: 253 takes 3 off, as the source's wrapping sum does.</param>
    public static byte HalfSteps(byte movement, CombatSide side, byte partyModifier) =>
        Capped((movement + (side == CombatSide.Player ? unchecked((sbyte)partyModifier) : 0)) * 2);

    private static byte Capped(int value) => (byte)Math.Clamp(value, 0, byte.MaxValue);
}
