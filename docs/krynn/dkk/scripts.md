# DKK scripts

`DeathKnightsOfKrynn.Formats.Scripting.ScriptMachine` runs DKK's scripts. The
script format is shared with CoK (`ModernGoldBox.Formats`); each game has its
own table of operand counts. DKK's command numbers never fall back to CoK's.

## What runs

A new game runs on the user's DKK data (checked 2026-12-21 with a scratch
harness, not a test) from script 16 through the jump to script 36, which loads
map 36 and wall set 1, to the walk to the outpost commander. All scripts in
`ECL1`-`ECL3` decode.

Commands run by the machine: `$00`-`$09`, `$13`-`$1B`, `$20`, `$23`,
`$0A`, `$10`, `$1F`, `$25`, `$26`, `$29`, `$2A`, `$2F`, `$30`, `$35`, `$0C`, `$0D`, `$1C`, `$27`, `$3B`, `$3E` (`$0A`, `$3B` and `$3E` need `ScriptMachine.Party`), the `$2D` calls that redraw
and step forward, and `$21` for the map.

## Stubs and what they leave unverified

| Stub | Commands | Unverified until |
| --- | --- | --- |
| Shown to the host as events, nothing drawn or played | text, menus, `$0E`, `$2C`, `$33` | phase 7 |
| Resolved to wall set loads; the host loads the files | `$37` (`WallSetsEvent`) | done: the first map draws |
| Passed on as `CommandEvent`, no effect | load monster `$0B`, damage `$2E`, clock `$34`, camp `$38`, delay `$3A`, shop `$3C`, clear box `$3D`, award experience `$41` | phases 4-6 |
| Combat raises `CombatEvent` and the script goes on as if it were won | `$24` | phase 6 |
| Restoring the saved character on exit, the party redraw after `$3E`, item templates for `$27`, and `$7F12` (disk swap) | `EclLoadCharacter`, `EclDump`, `EclTreasure`, `SpecialWriteZ1` | phases 5-7 |
| The host draws `$0C` and `$0D` (`MonsterEvent`: sprite, picture, distance 0-2) | | phase 6 |
| The host shows `$1F` and types `$10` (`JournalEntryEvent`, `InputStringEvent`) | | phase 7 |
| Wall and ceiling colours (`$C059`, `$C05F`) | | never: only the CGA view reads them (`mapview.pas:66-74`) |

Every other command stops with `NotSupportedException`. With no party,
agreeing to help with healing in script 36 now ends in "NO USEFUL SPELLS ARE
READY!" and the opening runs to its end (checked 2026-12-22 on the user's DKK
data, with a scratch harness). With a party that has the healing spell
memorized (checked 2026-12-22 with the user's CoK slot A, imported), the script takes that branch: "YOU CAST THE SPELL.", "A YOUNG MAN IS HEALED!", and the opening runs to its end. The cast itself (spell slot cleared, healing applied) is by the script writing the character window; the party is kept on `ScriptMachine.Party`.

## Walking with the move hooks (checked 2026-12-22)

With the user's DKK data and CoK slot A as the party, a scratch harness walked
map 36 at random (turns and `PartyMovement.StepWithScripts`, answering yes/no
and menus at random): eight seeds of 20,000 moves, with no unported command
beyond those above. `$2E` (the carrion snakes in the cemetery), `$3C` (shops),
`$41` and combat reach the host only as stubs, so the party takes no damage
and gets no experience yet. Script 36 jumps to script 35 for the fight.
`$2E` needs the saving throw and damage rules (`FxEngine.RollSavingThrow`,
`EclInflictDamage`), so it comes with combat.

## Monsters

`$0C` SETUP MONSTER, `$0D` APPROACH and `$1C` CLEAR MONSTERS run: the machine keeps
the sprite, picture, direction flags, the distance at `$7EC1` (the nearer of the
script's greatest distance and the open cells ahead, two at most) and the monster
count, icon slot and treasure pool. `$0B` LOAD MONSTER is not ported: it needs the
raw monster record (`MON1CHA`, with `MON1ITM`, `MON1WIZ` and `MON1SPC` for items,
spells and effects; `saveload.pas:556`, `LoadCreatureData`), and DKK has no reader
for that record yet. It is passed on as a stub, so a fight starts with no monsters.

## Source defects kept

- A false `IF` steps over too few operands of `$0C`, `$15`, `$25`, `$26`,
  `$27`, `$2B`, `$31`, `$34` and `$36` (`eclmenu.pas:884-898`). No shipped
  script has an `IF` before one of them.

- `LOAD PIECES` with 127 first (`eclvm.pas:659-660`) loads block 0 into slot 1.
  Block 0 has no archive suffix (`view3d.pas:468-474`), so the host ignores it.
  No shipped script is known to do this.
