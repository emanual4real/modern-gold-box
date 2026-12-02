namespace ChampionsOfKrynn.Core.Items;

public sealed record BaseItemDefinition(
    byte Slot,
    byte Hands,
    byte LargeDamageRolls,
    byte LargeDamageDice,
    sbyte LargeDamageModifier,
    byte RateOfFire,
    byte ArmorDescription,
    byte DefenseFlags,
    byte WeaponFlag,
    byte SmallDamageRolls,
    byte SmallDamageDice,
    sbyte SmallDamageModifier,
    byte Range,
    byte ClassMask,
    byte Properties);
