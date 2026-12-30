namespace ModernGoldBox.Core.Items;

/// <summary>
/// The per-kind record of a base item, read from the ITEMS file: DKK's TBaseItem (types.pas, lines 255-278) and Pool of
/// Radiance's TItemRow (POOLVARS.PAS:555-575), which lay out the same sixteen bytes.
/// The two damage modifiers are Bytes in DKK's declaration; the source casts them to ShortInt where it adds them
/// (combatai.pas:CalcWeaponPriority), see <see cref="SignedDamageModifier"/>.
/// </summary>
/// <param name="Slot">Where it is worn or held.</param>
/// <param name="Hands">Hands it takes.</param>
/// <param name="DamageRollsLarge">A weapon's damage against a large target: dice rolled.</param>
/// <param name="DamageDiceLarge">A weapon's damage against a large target: sides of each die.</param>
/// <param name="DamageModifierLarge">A weapon's damage against a large target: the bonus, as a byte.</param>
/// <param name="RateOfFire">A missile weapon's attacks per round.</param>
/// <param name="ArmorBonus">Bit 7 set when it counts toward armor class.</param>
/// <param name="WeaponClass">0 slashing, 1 piercing, $80 bashing.</param>
/// <param name="WeaponClassTail">The byte after the class; the source's comment says it is loaded from ITEMS.</param>
/// <param name="DamageRolls">Damage against a small or medium target: dice rolled.</param>
/// <param name="DamageDice">Damage against a small or medium target: sides of each die.</param>
/// <param name="DamageModifier">Damage against a small or medium target: the bonus, as a byte.</param>
/// <param name="Range">A weapon's range; 0 and 255 count as 1 in the AI.</param>
/// <param name="ClassMask">The classes that may use it.</param>
/// <param name="Flags">Bit $08 marks a launcher.</param>
/// <param name="FlagsTail">The byte after the flags; the source's comment says it is loaded from ITEMS.</param>
public readonly record struct BaseItem(
    byte Slot,
    byte Hands,
    byte DamageRollsLarge,
    byte DamageDiceLarge,
    byte DamageModifierLarge,
    byte RateOfFire,
    byte ArmorBonus,
    byte WeaponClass,
    byte WeaponClassTail,
    byte DamageRolls,
    byte DamageDice,
    byte DamageModifier,
    byte Range,
    byte ClassMask,
    byte Flags,
    byte FlagsTail)
{
    /// <summary>The size of a record in the ITEMS file.</summary>
    public const int Length = 16;

    /// <summary><c>ShortInt(info.damageModifier)</c>.</summary>
    public sbyte SignedDamageModifier => unchecked((sbyte)DamageModifier);

    /// <summary>Flag bit $08, which <c>CalcWeaponPriority</c> reads as a launcher that fires more than once.</summary>
    public bool IsLauncher => (Flags & 0x08) != 0;
}
