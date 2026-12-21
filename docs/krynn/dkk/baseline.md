# Death Knights of Krynn: baseline

Recorded 2026-12-21 for phase 0 of [PLAN.md](../../PLAN.md).

| Item | Value |
|---|---|
| Product and release | *Death Knights of Krynn*, DOS v1.1 |
| Pascal reference | `origin source/death-knights-of-krynn/`, local revision `b0d249bbb7d3a10e09e5b8612e09f0bca8d33803` ("initial commit") |
| Upstream revision cited by the comparison | `0ae5c4a3c29ecc90c3dc7636b9609381260f98f7`; not compared file by file with the local tree |
| Game files | `original content/Death Knights of Krynn/GAME/DKK/` |
| Toolchain | TP 6.0 (1991), TASM 1.0, EXEPACK 4.06, DOSBox-X 2026.10.01 |

## Rebuild of the original

The build was run on a copy of the source outside the repository, with the
`drive_c` tools of `origin source/champions-of-krynn/` copied into it:

```sh
SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy ./build.sh
```

```text
START.EXE  5426c2098b92eb0712e8a238a07fa3923fbb494a2667f3a16eb3be25c1f3a458  identical to SSI's
GAME.OVR   fdbe7265ac9b04c67f8648331d9845bf33c6a1438e676389eae3f4526796c817  identical to SSI's
```

"SSI's" means the hashes recorded in `build.sh`.

Against the local game files:

- `GAME.OVR` is identical to the rebuild.
- `START.EXE` has the same length and differs in 2 bytes, at 1-based offsets
  896 and 897. The source README says copies sold today have the copy
  protection check removed; that these two bytes are that change has not been
  confirmed by disassembly.

## DAX archives

`ModernGoldBox.Formats.DaxArchiveCodec.Read` decoded every `.DAX` file of the
local DKK game directory: 50 archives, 631 entries, no failures. (The same run
decoded 52 CoK archives, 781 entries, no failures.)

`PIC1.DAX`, `SPRIT2.DAX` and `SPRIT3.DAX` each repeat one entry ID. DKK's
`LoadDax` (`daxio.pas`, lines 363-400) stops at the first match, as
`DaxArchiveCodec.GetEntry` does.

`DecompressDax`, `OpenDax` and `LoadDax` in the two games' `daxio.pas` read the
same directory and run-length layout; they differ in names and in how sound is
paused. This says nothing about the contents of the decoded entries.

## Routine tracker

[pascal-routine-mapping.csv](./pascal-routine-mapping.csv) holds 901 DKK
routines, all **Not started**.
`python3 tools/pascal_source_inventory.py` regenerates this game's
[tracker](./pascal-function-implementation-tracker.md) and CoK's.
