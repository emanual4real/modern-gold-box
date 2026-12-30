namespace ModernGoldBox.Core;

/// <summary>
/// The rules by which armor and the load a character carries slow it down, the same in Champions of Krynn
/// (charhlp.pas:378-390, 436-455, 887-906) and Death Knights of Krynn (charhlp.pas:380-395, 440-459, 922-940): the
/// comparison found each routine identical but for layout and names.
/// </summary>
public static class CarryingRules
{
    private const byte HeavyArmorMovement = 6;
    private const byte MediumArmorMovement = 9;
    private const int MediumArmorWeight = 399;
    private const int LightArmorWeight = 150;

    private const int BaseLoad = 1500;

    /// <summary>
    /// The most a character may carry: 1500 and the allowance for its strength on the translated scale (viewchar.pas and
    /// PoR OVL21.PAS:CarryLimit).
    /// </summary>
    public static int Capacity(int translatedStrength) => BaseLoad + WeightAllowance(translatedStrength);

    /// <summary>
    /// ArmorMoveAdjust: the movement that readied body armor leaves: the base movement up to 150 in weight, 9 up to
    /// 399, else 6; magic armor (a plus) adds 3 when that leaves 9 or less.
    /// </summary>
    /// <param name="baseMovement">The character's base movement.</param>
    /// <param name="weight">The armor's weight.</param>
    /// <param name="plus">The armor's plus; any value but 0 counts as magic.</param>
    public static byte ArmorMovement(byte baseMovement, ushort weight, sbyte plus)
    {
        var movement = weight switch
        {
            <= LightArmorWeight => baseMovement,
            <= MediumArmorWeight => MediumArmorMovement,
            _ => HeavyArmorMovement,
        };
        if (plus != 0 && movement <= MediumArmorMovement)
        {
            movement = unchecked((byte)(movement + 3));
        }

        return movement;
    }

    /// <summary>
    /// EncumbranceAdjust: the movement after the load: the weight carried past the allowance changes nothing up to 512,
    /// then steps down to 9 (up to 768), 6 (up to 1024) and 3. The movement is only ever lowered.
    /// </summary>
    /// <param name="currentMovement">The movement so far.</param>
    /// <param name="encumbrance">The weight carried.</param>
    /// <param name="weightAllowance">See <see cref="WeightAllowance"/>.</param>
    public static byte EncumbranceMovement(byte currentMovement, int encumbrance, int weightAllowance)
    {
        var excess = Math.Max(0, encumbrance - weightAllowance);
        var movement = excess switch
        {
            <= 512 => currentMovement,
            <= 768 => (byte)9,
            <= 1024 => (byte)6,
            _ => (byte)3,
        };
        return movement < currentMovement ? movement : currentMovement;
    }

    /// <summary>
    /// WeightAllowance: the extra weight a character may carry for its strength on the translated scale (0..17 as is, 18
    /// by exceptional strength to 23, 19..25 as 24..30), from -350 at 1..3 to 15000 at 30, and 0 at 8..11.
    /// </summary>
    public static int WeightAllowance(int translatedStrength) => translatedStrength switch
    {
        >= 1 and <= 3 => -350,
        >= 4 and <= 5 => -250,
        >= 6 and <= 7 => -150,
        >= 12 and <= 13 => 100,
        >= 14 and <= 15 => 200,
        16 => 350,
        >= 17 and <= 21 => (translatedStrength - 17) * 250 + 500,
        >= 22 and <= 26 => (translatedStrength - 22) * 1000 + 2000,
        27 => 7500,
        >= 28 and <= 30 => (translatedStrength - 28) * 3000 + 9000,
        _ => 0,
    };
}
