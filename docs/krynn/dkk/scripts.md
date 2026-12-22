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
`$0A`, `$25`, `$26`, `$29`, `$2A`, `$2F`, `$30`, `$35`, `$3B` (both need `ScriptMachine.Party`), the `$2D` calls that redraw
and step forward, and `$21` for the map.

## Stubs and what they leave unverified

| Stub | Commands | Unverified until |
| --- | --- | --- |
| Shown to the host as events, nothing drawn or played | text, menus, `$0E`, `$2C`, `$33` | phase 7 |
| Resolved to wall set loads; the host loads the files | `$37` (`WallSetsEvent`) | done: the first map draws |
| Passed on as `CommandEvent`, no effect | monsters `$0B`-`$0D`, `$1C`, clock `$34`, camp `$38`, delay `$3A`, clear box `$3D` | phases 4-6 |
| Combat raises `CombatEvent` and the script goes on as if it were won | `$24` | phase 6 |
| `$0A` bit 7 (remove a member, redraw the party), restoring the saved character on exit, and `$7F12` (disk swap) | `EclLoadCharacter`, `SpecialWriteZ1` | phase 7 |
| Wall and ceiling colours (`$C059`, `$C05F`) | | never: only the CGA view reads them (`mapview.pas:66-74`) |

Every other command stops with `NotSupportedException`. With no party,
agreeing to help with healing in script 36 now ends in "NO USEFUL SPELLS ARE
READY!" and the opening runs to its end (checked 2026-12-22 on the user's DKK
data, with a scratch harness). With a party that has the healing spell
memorized (checked 2026-12-22 with the user's CoK slot A, imported), the script takes that branch: "YOU CAST THE SPELL.", "A YOUNG MAN IS HEALED!", and the opening runs to its end. The cast itself (spell slot cleared, healing applied) is by the script writing the character window; the party is kept on `ScriptMachine.Party`.

## Source defects kept

- A false `IF` steps over too few operands of `$0C`, `$15`, `$25`, `$26`,
  `$27`, `$2B`, `$31`, `$34` and `$36` (`eclmenu.pas:884-898`). No shipped
  script has an `IF` before one of them.

- `LOAD PIECES` with 127 first (`eclvm.pas:659-660`) loads block 0 into slot 1.
  Block 0 has no archive suffix (`view3d.pas:468-474`), so the host ignores it.
  No shipped script is known to do this.
