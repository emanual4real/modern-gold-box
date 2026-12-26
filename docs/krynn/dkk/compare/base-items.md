# The base-item table (`ITEMS`): Champions of Krynn and Death Knights of Krynn

Compared on 2026-12-22: `types.pas` (`TBaseItem`: CoK 624-643, DKK 255-278), `gameinit.pas:232-234` (DKK reads the file)
and the two games' local `ITEMS` files.

## What the file is

`ITEMS` is 2 header bytes, then 128 records of 16 bytes (2,050 bytes) in both games. DKK's `GDVars.baseItems` has 129
entries (`gdvars.pas:334`) and the source reads `SizeOf(baseItems)` = 2,064 bytes without checking the count
(`gameinit.pas:233`), so the 129th record stays zero. A record is indexed by an item's `itemType`.

| Byte | CoK field | DKK field |
| --- | --- | --- |
| 0 | `slot` | `slot` |
| 1 | `hands` | `hands` |
| 2-3 | `dmgLgRolls`, `dmgLgDice` | `damageRollsLarge`, `damageDiceLarge` |
| 4 | `dmgLgMod` (ShortInt) | `damageModifierLarge` (Byte) |
| 5 | `rateOfFire` | `rateOfFire` |
| 6 | `acDescr` | `armorBonus` (bit 7: counts toward armor class) |
| 7 | `defenseFlags` | `wpnClass` (0 slashing, 1 piercing, $80 bashing) |
| 8 | `weaponFlag` (unused) | `wpnClassTail` ("loaded from ITEMS") |
| 9-10 | `dmgSmRolls`, `dmgSmDice` | `damageRolls`, `damageDice` |
| 11 | `dmgSmMod` (ShortInt) | `damageModifier` (Byte, cast to ShortInt where it is added) |
| 12-15 | `range`, `classMask`, `props`, `propsTail` | `range`, `classMask`, `flags`, `flagsTail` |

The two files differ in two bytes only, for types 39 and 45 (`../import.md`).

## Port state

DKK owns its record and table (`DeathKnightsOfKrynn.Core.Items.BaseItem`, `BaseItemTable`) and reader
(`DeathKnightsOfKrynn.Formats.Items.BaseItemFileReader`), with DKK's names and types. They are not shared with CoK's
`BaseItemRecordCodec`: the layout is the same, but the two games name bytes 6-8 differently and this comparison did not
settle what each means in play. Sharing the reader waits until a second use shows the fields are the same.

Done 2026-12-22: the reader; `combatai.pas:CalcWeaponPriority` (583-601, now `Krynn.Core` `WeaponAndArmorRules.WeaponScore`). A kind past 128 is
an error in C#; the source reads past the array (SOURCE DEFECT, noted in `BaseItemTable`).

Done 2026-12-22: `EquippedSlots` (the `equipped[0..12]` array and `handsEquipped`, filled from the items as
`RecalcStats` does, `charhlp.pas:709-745`), `RangedWeapons` (`HasRangedWeapon`, `HasThrowableWeapon`,
`FindDamagingRangedWeapon`, `charhlp.pas:1583-1633`) and `AttackRates.RecalcAttacksLeft` (`cbtacts.pas:565-598`). The source
keeps `equipped[]` until the next `RecalcStats`; the port builds it from the items when asked (a PORT DEFECT, noted in
`EquippedSlots`), so the two differ only between a change to an item and the next `RecalcStats`.

Unimplemented: loading the file at start-up (`gameinit.pas:InitializeGame`), and what needs the table next:
`EquipWeaponAndArmor`, `RecalcMovement` (with `ArmorMoveAdjust` and `EncumbranceAdjust`), the armor routines and the rest
of `RecalcStats`.

## Decisions

| # | Question | Default | Answer |
| --- | --- | --- | --- |
| 1 | One shared reader and record for both games, or one each | One each until the byte 6-8 meanings are compared | Open: the port keeps them apart for now (2026-12-22) |
| 2 | A kind past 128 | Error (the source reads past the array) | Open |
