# `fxengine.pas` rolls and DAMAGE: Champions of Krynn and Death Knights of Krynn

Sources compared on 2026-12-22 with `tools/pascal_routine_compare.py` and by reading
both: CoK `fxengine.pas:549-629`, `eclvm.pas:1484-1575`; DKK `fxengine.pas:587-675`,
`eclvm.pas:1155-1246`, `eclmenu.pas:900-925`, `charhlp.pas:1323-1351`.

## What is the same

- `RollDice` (the tool calls it renamed): a sum of `count` dice, kept in a byte so
  it wraps. DKK uses the shared `ModernGoldBox.Engine.DiceRoller`.

## What differs

| Routine | CoK | DKK |
| --- | --- | --- |
| `RollSavingThrow` | no Dancing check | effect 57 (Dancing) makes the roll 1, so the throw fails even on a 20 |
| `RollSavingThrow`, mage test | `ShortInt(classLevels[MAGE]) > 0` | `classLevels[MAGE] > 0` (same for any real level) |
| `DAMAGE`, save modifier | `attack and $1F` | `attack and $0F` (bit $10 is the half-on-save flag) |
| `DAMAGE`, bit $10 and a made save | the **full** damage is dealt | **half** the damage is dealt |
| `DAMAGE`, end | marks the party lost when no member is `inPlay` | when no member is `enabled`; same text, "The entire party is killed!" |
| `EclInflictDamage` | | the dead are skipped; "dies" when the hit points plus 10 are below the damage |

CoK's full damage on a made save with bit $10 looks like a defect, but it is CoK's
behaviour and is left alone there. DKK's half damage is what its source does and what
the port does, since each game keeps its own rules.

## Port state

`DeathKnightsOfKrynn.Core.Combat.CombatRolls` has `RollSavingThrow`,
`AttackRollNoAttacker` and `InflictDamage` (outside combat). `ScriptMachine` runs `$2E`.

Unimplemented, and visible to the player:

- The effect handlers run inside a saving throw (condition 12) and an attack roll
  (condition 16, `fxengine.pas:447-495`): Protection from Evil, Shield, Resist Fire
  and Cold, Prayer, Cursed, Bark Skin, Invisible, Blinking, Magic Cloak and others
  do nothing to those rolls. They arrive with the effect engine (phase 5).
- Inside a fight `InflictDamage` also sets the dying turns, the team count and the
  initiative; fights are not ported.
- The message window's paging and the party redraw (`eclmenu.pas:915-924`): each hit
  is one text, and the script ends with a continue prompt.

## Source quirks kept

- `fxengine.pas:645` stores the saving-throw total in a byte, so a negative total
  wraps to a high number and passes. A cursed character can therefore save more
  easily on a low roll. Kept and marked `SOURCE DEFECT`.
- A save type of 5 to 7 reads past the five saves (`fxengine.pas:658`); the three
  fields that follow in the record (movement, highest level, undead level) are used.
