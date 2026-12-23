# DKK exploration view

`--game dkk` (or the startup screen) plays the new game's opening and draws
the first map, map 36, in DKK's own view. Checked 2026-12-21 against the
user's DKK data: a headless render of the frame, looked at by eye, not the
window itself (the shell has no display).

## What shares code with CoK

| Piece | Where | Why shared |
| --- | --- | --- |
| Wall slice list (`Display3DMapView`) | `ModernGoldBox.Formats.ExplorationViewportBuilder` | Token comparison with `pascal_routine_compare.py`: only names and layout differ |
| Picture reading | `ModernGoldBox.Formats.DaxPictureCodec` | `compare/blit.md`; `countOf255IsFull` carries the one difference |
| Map, wall type lookup | `ModernGoldBox.Formats.GeoMap` | phase 3 slice 1 |

## What differs

- **Symbols.** A wall type is a row of 156 symbol numbers in `WALLDEF`; every
  number up to 255 is read from symbol set 0, so the 8x8 symbols of the wall
  set's own `8x8d` block. CoK shifts symbols across three sets of 70.
- **Wall set slots.** `WALLDEF` entries of five wall types go into
  `wallTileBuf` at entry `slot + n`. Script 36 loads block 1 into slot 0, so
  wall types 1-15 are its three entries.
- **Backdrop.** `BACK<disk>` (88x88) when the cell's event has bit 7, else
  `SKYGRND` entry 2 with entry 1 (the evening sky, 88x44) over it from hour 14.
  Both are loaded without a mask (`pictureMode` is 0), so they draw opaque.
  CoK draws sun and sky tiles from `SKY.DAX`.
- **Bands.** Sky colour from `skyColors[skyA or skyB]`, a 2-pixel floor band
  (colour 0, since `paletteFloor` is only set for CGA) and a dark grey ground.
- **Frame.** `Border.DrawViewFrame`: all symbols from set 4 (symbols 256-300,
  `8x8d1` block 202), moon phases in the top row.

## Stubs and unverified

- The view is drawn once from where the script ended (`ScriptMachine`: map 36
  at (6, 9) facing south). The story's text, pictures and the fight are
  skipped (`DeathKnightsOfKrynnApp.Start`); the rest question is answered no.
- No party box, no automap (`DrawAutoMap`), no text
  window. The panel at the right and the bottom text area are empty.
- The disk is fixed at 1.
- Symbol sets 1-3 are not loaded: nothing can draw from them.
- CGA and Tandy colours are not ported.
- `compare/blit.md` B-1 (frame count 255) is applied for DKK files only; CoK still
  counts 255.

## Turning and moving (`explore.pas`)

Compared 2026-12-21 with `pascal_routine_compare.py explore`: `MoveForward`,
`MovePartyForward3D` and `MovePartyWilderness` match CoK's apart from names; the
rest (`MapMainMenu`, `ResolveMovement`) is laid out differently, and CoK's
lock, bash and spell routines (`BashDoor`, `PickLock`, `PartyCastsKnock`, ...)
are not in DKK's `explore.pas`.

`PartyMovement` ports the arrow row and the step: Left and Right turn a quarter,
Down about, Up steps when the barrier ahead is 1 (a wall with barrier bits 0 or
2 stops the party), wrapping at the edge and setting the leave-map flag. A step
takes a minute, ten while searching, and a new day steps the moons.

Not ported: the horizontal menu around the arrow row (automap, cast, view,
search, wait), the overland step, the step sound,
effect time-outs, and ageing. In the window: arrow keys, Escape quits.

## Party and saves

- `--party <path>` imports a party when a new game starts: a Champions of
  Krynn slot save (its six members and vault funds), a character file of
  either game, or a folder of character files (`PartyFileLoader`). Checked
  2026-12-21 with `saves/slotA.cok-save.json`: six members came in. The party is
  held, not shown (no roster or party box yet).
- F5 writes `saves/dkk-quicksave.json` (`--save-directory` changes the folder);
  F7 loads it, and `--load <path>` starts from a save. The file is the port's
  own JSON (`DkkGameSave`): disk, script, place, the three script zones, the
  wall sets in memory and the party. A save of the opening and its reload draw
  the same frame (checked with the real data, by a scratch harness).
- Not saved because nothing exists yet: monsters, options and the other
  `GDVars`. The party limits of `chargen.pas` and `RecalcStats` are still
  unported (import.md).

## Scripts around a step

The up arrow runs the area's before-move script, the step, then its after-move
script, and a script that jumps to another runs the new one first
(`ScriptMachine.MoveParty`, `eclvm.pas:GameLoop` lines 1809-1830). A random
walk of 400 moves and turns on map 36 with the real scripts ran without
reaching a command the machine lacks. A script that does reach one stops with a
message on the console and play goes on. Not ported: the search and camp loop
before the before-move script, and the other map menu choices.
