# Champions of Krynn to Death Knights of Krynn source diffs

Unified diffs of `origin source/champions-of-krynn` (old side, `-`) against
`origin source/death-knights-of-krynn` (new side, `+`). Files are paired by path.
Each diff is at the same relative path under `diff/`, with `.diff` appended. Git ignores `diff/`,
so the links below work only where the diffs have been generated.
Generated with `git diff --no-index --histogram`; comments and whitespace are included.

Release, source revision, rebuild and routine tracker: [baseline](baseline.md).

Work lists: [remaining-work](remaining-work.md) (everything left), [loop-queue](loop-queue.md), [acceptance by system](pending/README.md). Other notes: [view](view.md), [monsters](monsters.md), [save-format](save-format.md). Per-unit comparisons are in `compare/`; finished one-off documents are in `docs/archived/dkk/`.

Importing CoK characters: [import](import.md). One list of spell and effect ids:
[unified-ids](unified-ids.md). Script status: [scripts](scripts.md).

## Routine comparisons

Read a unit's comparison below before its Pascal source. For a unit without
one, `tools/pascal_routine_compare.py` lists which routines differ, ignoring
comments, layout and consistent renames:

```sh
python3 tools/pascal_routine_compare.py eclvm view3d
python3 tools/pascal_routine_compare.py --show GetMapEvent
```

Its output is a reading guide, not evidence that behavior matches: see the top
of the tool for what it does not compare.

- [classcal.pas](compare/classcal.md)
- [money.pas](compare/money.md)
- [gametime.pas](compare/gametime.md)
- [temple.pas](compare/temple.md)
- [pathing.pas](compare/pathing.md)
- [cbtmap.pas](compare/cbtmap.md)
- [postcbt.pas](compare/postcbt.md)
- [blit.pas](compare/blit.md)
- [charhlp.pas](compare/charhlp.md)
- [camp.pas](compare/camp.md)
- [combatst.pas](compare/combatst.md)
- [shop.pas](compare/shop.md)
- [the ITEMS base-item table](compare/base-items.md)
- [fxengine.pas rolls and DAMAGE](compare/fxengine.md)
- [Character parts](compare/character-parts.md)
- [The COMBAT command](compare/combat-flow.md)
- [menucore.pas](compare/menucore.md): the shared menus (slice 1 of the shared screens)

Each comparison ends with a **Decisions** list, to record which game's rule the port uses (CoK, DKK or both)
and whether to keep or fix each source defect.

## Pairs that do not compare line by line

- `src/blit.asm`: CoK is written with `PROC` blocks, arguments and comments; DKK uses plain labels
  and different layout. The diff replaces the whole file. The same public blitter names appear in both.
- `src/sounddrv.asm`: the diff replaces the whole file. DKK holds the driver's data region as raw `db`
  bytes, and its public names differ in part (`VoiceWriteA`, `VoiceWriteB` against
  `ProgramSpeakerVoices`, `ProgramTandyVoices`).
- Other low percentages are not caused by comments alone: with comments, case and spacing removed,
  `gdconsts.pas` has 4% of lines in common, `effhndlr.pas` 13%, `types.pas` 19% and `magic.pas` 22%,
  while `blit.pas` has 86%. Where routine names match, compare those routines side by side.

## Files with diffs

"Lines in common" is the number of unchanged lines divided by the length of the longer file.
"Routines" counts procedure and function names: in both / only Champions / only Death Knights.
Names in assembly files are not counted.

| File | CoK lines | DKK lines | Added | Removed | Lines in common | Routines |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| [build.sh](diff/build.sh.diff) | 210 | 210 | 5 | 5 | 98% | - |
| [build/BUILD.BAT](diff/build/BUILD.BAT.diff) | 47 | 37 | 26 | 36 | 23% | - |
| [src/TPC.CFG](diff/src/TPC.CFG.diff) | 12 | 12 | 1 | 1 | 92% | - |
| [src/blit.asm](diff/src/blit.asm.diff) | 961 | 909 | 909 | 961 | 0% | - |
| [src/blit.pas](diff/src/blit.pas.diff) | 1137 | 1093 | 119 | 163 | 86% | 28 / 0 / 0 |
| [src/border.pas](diff/src/border.pas.diff) | 306 | 213 | 118 | 211 | 31% | 8 / 1 / 0 |
| [src/camp.pas](diff/src/camp.pas.diff) | 1202 | 1359 | 1012 | 855 | 26% | 32 / 1 / 4 |
| [src/cbtacts.pas](diff/src/cbtacts.pas.diff) | 1988 | 2248 | 1775 | 1515 | 21% | 33 / 3 / 6 |
| [src/cbtmap.pas](diff/src/cbtmap.pas.diff) | 630 | 713 | 441 | 358 | 38% | 22 / 1 / 4 |
| [src/chargen.pas](diff/src/chargen.pas.diff) | 2224 | 2269 | 1944 | 1899 | 14% | 18 / 6 / 2 |
| [src/charhlp.pas](diff/src/charhlp.pas.diff) | 1813 | 1879 | 1289 | 1223 | 31% | 48 / 5 / 11 |
| [src/classcal.pas](diff/src/classcal.pas.diff) | 399 | 277 | 162 | 284 | 29% | 5 / 5 / 0 |
| [src/combat.pas](diff/src/combat.pas.diff) | 614 | 599 | 458 | 473 | 23% | 11 / 3 / 2 |
| [src/combatai.pas](diff/src/combatai.pas.diff) | 899 | 724 | 555 | 730 | 19% | 12 / 3 / 3 |
| [src/combatst.pas](diff/src/combatst.pas.diff) | 878 | 867 | 648 | 659 | 25% | 22 / 2 / 2 |
| [src/copyprot.pas](diff/src/copyprot.pas.diff) | 110 | 92 | 65 | 83 | 25% | 2 / 1 / 0 |
| [src/daxio.pas](diff/src/daxio.pas.diff) | 379 | 413 | 162 | 128 | 61% | 17 / 0 / 3 |
| [src/eclmenu.pas](diff/src/eclmenu.pas.diff) | 1151 | 946 | 620 | 825 | 28% | 28 / 4 / 2 |
| [src/eclvm.pas](diff/src/eclvm.pas.diff) | 2156 | 1837 | 1275 | 1594 | 26% | 52 / 8 / 7 |
| [src/effhndlr.pas](diff/src/effhndlr.pas.diff) | 2238 | 1958 | 1460 | 1740 | 22% | 63 / 48 / 42 |
| [src/emptyc.pas](diff/src/emptyc.pas.diff) | 7 | 9 | 3 | 1 | 67% | - |
| [src/explore.pas](diff/src/explore.pas.diff) | 547 | 241 | 185 | 491 | 10% | 5 / 9 / 0 |
| [src/fixmain.pas](diff/src/fixmain.pas.diff) | 152 | 103 | 65 | 114 | 25% | - |
| [src/fxengine.pas](diff/src/fxengine.pas.diff) | 1146 | 1184 | 911 | 873 | 23% | 28 / 4 / 2 |
| [src/gameboot.pas](diff/src/gameboot.pas.diff) | 221 | 212 | 132 | 141 | 36% | 0 / 1 / 1 |
| [src/gameinit.pas](diff/src/gameinit.pas.diff) | 316 | 327 | 221 | 210 | 32% | 2 / 1 / 1 |
| [src/gameio.pas](diff/src/gameio.pas.diff) | 235 | 228 | 121 | 128 | 46% | 8 / 1 / 3 |
| [src/gametime.pas](diff/src/gametime.pas.diff) | 560 | 536 | 145 | 169 | 70% | 16 / 1 / 0 |
| [src/gdconsts.pas](diff/src/gdconsts.pas.diff) | 1139 | 2422 | 2267 | 984 | 6% | - |
| [src/gdvars.pas](diff/src/gdvars.pas.diff) | 822 | 813 | 661 | 670 | 18% | - |
| [src/heaperr.pas](diff/src/heaperr.pas.diff) | 42 | 41 | 15 | 16 | 62% | 1 / 0 / 0 |
| [src/includes/c_class.pas](diff/src/includes/c_class.pas.diff) | 23 | 24 | 2 | 1 | 92% | - |
| [src/includes/c_cond.pas](diff/src/includes/c_cond.pas.diff) | 19 | 24 | 8 | 3 | 67% | - |
| [src/includes/c_dir.pas](diff/src/includes/c_dir.pas.diff) | 25 | 20 | 2 | 7 | 72% | - |
| [src/includes/c_effect.pas](diff/src/includes/c_effect.pas.diff) | 23 | 110 | 96 | 9 | 13% | - |
| [src/includes/c_ega.pas](diff/src/includes/c_ega.pas.diff) | 20 | 12 | 2 | 10 | 50% | - |
| [src/includes/c_ifc.pas](diff/src/includes/c_ifc.pas.diff) | 23 | 25 | 3 | 1 | 88% | - |
| [src/includes/c_keys.pas](diff/src/includes/c_keys.pas.diff) | 23 | 22 | 1 | 2 | 91% | - |
| [src/includes/c_npc.pas](diff/src/includes/c_npc.pas.diff) | 12 | 15 | 4 | 1 | 73% | - |
| [src/includes/c_side.pas](diff/src/includes/c_side.pas.diff) | 12 | 12 | 1 | 1 | 92% | - |
| [src/includes/c_spell.pas](diff/src/includes/c_spell.pas.diff) | 11 | 68 | 58 | 1 | 15% | - |
| [src/includes/c_stat.pas](diff/src/includes/c_stat.pas.diff) | 16 | 16 | 1 | 1 | 94% | - |
| [src/includes/c_status.pas](diff/src/includes/c_status.pas.diff) | 24 | 20 | 2 | 6 | 75% | - |
| [src/includes/c_terr.pas](diff/src/includes/c_terr.pas.diff) | 18 | 18 | 4 | 4 | 78% | - |
| [src/includes/c_video.pas](diff/src/includes/c_video.pas.diff) | 14 | 20 | 10 | 4 | 50% | - |
| [src/intro.pas](diff/src/intro.pas.diff) | 138 | 82 | 60 | 116 | 16% | 4 / 0 / 0 |
| [src/joystick.asm](diff/src/joystick.asm.diff) | 106 | 105 | 22 | 23 | 78% | - |
| [src/joystick.pas](diff/src/joystick.pas.diff) | 253 | 236 | 115 | 132 | 48% | 6 / 0 / 0 |
| [src/magic.pas](diff/src/magic.pas.diff) | 2747 | 2955 | 2157 | 1949 | 27% | 97 / 18 / 22 |
| [src/mapcurs.pas](diff/src/mapcurs.pas.diff) | 45 | 36 | 10 | 19 | 58% | 2 / 1 / 0 |
| [src/maptiles.pas](diff/src/maptiles.pas.diff) | 150 | 113 | 61 | 98 | 35% | 4 / 2 / 0 |
| [src/mapview.pas](diff/src/mapview.pas.diff) | 101 | 87 | 51 | 65 | 36% | 4 / 1 / 0 |
| [src/menucore.pas](diff/src/menucore.pas.diff) | 787 | 1039 | 867 | 615 | 17% | 15 / 5 / 27 |
| [src/modeinit.pas](diff/src/modeinit.pas.diff) | 11 | 12 | 6 | 5 | 50% | - |
| [src/money.pas](diff/src/money.pas.diff) | 914 | 596 | 381 | 699 | 24% | 16 / 6 / 0 |
| [src/mouse.pas](diff/src/mouse.pas.diff) | 193 | 155 | 63 | 101 | 48% | 8 / 0 / 0 |
| [src/pathing.pas](diff/src/pathing.pas.diff) | 316 | 313 | 134 | 137 | 57% | 7 / 1 / 0 |
| [src/portrait.pas](diff/src/portrait.pas.diff) | 264 | 163 | 123 | 224 | 15% | 6 / 5 / 0 |
| [src/postcbt.pas](diff/src/postcbt.pas.diff) | 703 | 577 | 346 | 472 | 33% | 10 / 3 / 0 |
| [src/saveload.pas](diff/src/saveload.pas.diff) | 834 | 1053 | 858 | 639 | 19% | 13 / 3 / 3 |
| [src/shop.pas](diff/src/shop.pas.diff) | 265 | 226 | 173 | 212 | 20% | 4 / 1 / 1 |
| [src/sounddrv.asm](diff/src/sounddrv.asm.diff) | 1016 | 832 | 829 | 1013 | 0% | - |
| [src/sounddrv.pas](diff/src/sounddrv.pas.diff) | 90 | 88 | 47 | 49 | 46% | 6 / 2 / 2 |
| [src/sym8x8.pas](diff/src/sym8x8.pas.diff) | 97 | 86 | 60 | 71 | 27% | 2 / 1 / 0 |
| [src/temple.pas](diff/src/temple.pas.diff) | 473 | 341 | 230 | 362 | 23% | 10 / 2 / 1 |
| [src/textrend.asm](diff/src/textrend.asm.diff) | 329 | 305 | 30 | 54 | 84% | - |
| [src/textrend.pas](diff/src/textrend.pas.diff) | 559 | 538 | 183 | 204 | 64% | 22 / 0 / 1 |
| [src/types.pas](diff/src/types.pas.diff) | 711 | 615 | 503 | 599 | 16% | - |
| [src/view3d.pas](diff/src/view3d.pas.diff) | 579 | 532 | 435 | 482 | 17% | 10 / 2 / 2 |
| [src/viewchar.pas](diff/src/viewchar.pas.diff) | 1214 | 1403 | 1075 | 886 | 23% | 25 / 4 / 4 |

## Identical files (no diff)

- `src/includes/c_race.pas`
- `src/includes/c_sound.pas`

## Only in Champions of Krynn

| File | Lines | Notes |
| --- | ---: | --- |
| `src/debug.pas` | 129 | ECL opcode names and debug trace output. No routine of the same name in DKK. |
| `src/includes/c_gbvm.pas` | 27 | Script memory address constants. DKK has no unit like it. `VIEW_3D` also names a constant in DKK `c_ifc.pas`; the other names do not occur. |
| `src/includes/c_init.pas` | 12 | Combat initiative constant. The name does not occur in DKK. |
| `src/includes/c_item.pas` | 12 | Item type constants. `HOOPAK` occurs in DKK `gdconsts.pas`; `HOLY_WATER_VIAL` does not occur. |
| `src/includes/c_screen.pas` | 12 | Prompt row constant. The name does not occur in DKK. |
| `src/sndload.asm` | 143 | INT8 timer and driver dispatch for `sndload.pas`. No routine of the same name in DKK. |
| `src/sndload.pas` | 113 | MIDI driver and sound effect loading. DKK handles music in `music.pas` and `musdrv.pas`; no routine names are shared. |

## Only in Death Knights of Krynn

| File | Lines | Notes |
| --- | ---: | --- |
| `src/includes/c_music.pas` | 14 | Music buffer size constants. The names do not occur in CoK. |
| `src/musdrv.pas` | 70 | Calls into the resident music driver. No routine of the same name in CoK. |
| `src/music.pas` | 98 | Switches between the sound effect and music drivers, loads `MUSIC.DAX`. Related in purpose to CoK `sndload.pas`, but no routine names are shared. |
| `src/vault.pas` | 98 | The vault screen (`PoolVault`), for storing money and items. No routine of the same name in CoK. |

## Not compared

- `README.md`, `.gitignore`, `.gitattributes`: not code.
- `death-knights-of-krynn/twin/` (`band-fit.md`, `dkk10-v-dkk11.md`, `dkk10-v-dkk11.json`, `pair-matrix.json`): analysis of DKK 1.0 against 1.1, with no CoK counterpart.
- `champions-of-krynn/build/logs/`, `obj/`, `drive_c/`: build output and local build tools.
