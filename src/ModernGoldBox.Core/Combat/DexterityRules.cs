namespace ModernGoldBox.Core.Combat;

/// <summary>charhlp.pas DexMissileAdjust (CoK 811-827, DKK 852-866): the same table in both games.</summary>
public static class DexterityRules
{
    /// <summary>charhlp.pas DexterityArmorAdjustment (CoK 796-811, DKK 836-850): what dexterity adds to the armor class figure.</summary>
    public static sbyte ArmorAdjustment(byte dexterity) => dexterity switch
    {
        >= 1 and <= 3 => -4,
        >= 4 and <= 6 => (sbyte)(dexterity - 7),
        >= 15 and <= 18 => (sbyte)(dexterity - 14),
        19 or 20 => 4,
        >= 21 and <= 23 => 5,
        24 or 25 => 6,
        _ => 0,
    };

    /// <summary>What dexterity adds to an initiative roll and to a missile's THAC0.</summary>
    public static sbyte MissileAdjustment(byte dexterity) => dexterity switch
    {
        <= 2 => -4,
        <= 5 => (sbyte)(dexterity - 6),
        >= 16 and <= 18 => (sbyte)(dexterity - 15),
        19 or 20 => 3,
        >= 21 and <= 23 => 4,
        24 or 25 => 5,
        _ => 0,
    };
}
