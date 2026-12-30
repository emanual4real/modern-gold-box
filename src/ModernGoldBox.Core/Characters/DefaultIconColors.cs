namespace ModernGoldBox.Core.Characters;

/// <summary>
/// The combat icon colors of a new character: each byte holds a color in its low nibble and the one 8 higher in its high nibble
/// (CoK gdconsts.pas:951, defIconColors, and chargen.pas:299-300). In order: body, arm, leg, hair and face, shield, weapon.
/// </summary>
public static class DefaultIconColors
{
    /// <summary>A new array of the six colors, the caller's to change.</summary>
    public static byte[] Create() => [0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7];
}
