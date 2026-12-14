namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The combat icon-animation slots that hold COMSPR pictures.
/// gameinit.pas:213-215 loads COMSPR pictures 0..11 into slots 13..24 and
/// picture 25 into slot 25, each with its second frame at picture + 128
/// (maptiles.pas:115-117 LoadIconAnim).
/// </summary>
public static class CombatIconSlot
{
    public const byte SpellProjectile = 18;
    public const byte EffectFlash = 22;
    public const byte DamageFlash = 23;
    /// <summary>
    /// cbtmap.pas:145 DOWNED_ANIMATION: the skull (COMSPR 11 and 139).
    /// </summary>
    public const byte Downed = 24;

    /// <summary>
    /// The combat cursor (cbtmap.pas:204 DrawCursorCell; COMSPR 25).
    /// </summary>
    public const byte Cursor = 25;

    public static byte ComsprPicture(byte slot) =>
        slot switch
        {
            >= 13 and <= 24 => checked((byte)(slot - 13)),
            25 => 25,
            _ => throw new ArgumentOutOfRangeException(
                nameof(slot),
                slot,
                "Only slots 13 to 25 hold COMSPR pictures."),
        };
}
