# `blit.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/blit.pas` (1137 lines)
- DKK: `origin source/death-knights-of-krynn/src/blit.pas` (1093 lines)

Findings come from reading the unit's diff and comparing the constants, color map types and image header sizes
it uses. Nothing was run. The nine blitters in `blit.asm` were **not** compared.

## Summary

**The Pascal routines behave the same apart from how an image with 255 frames is counted.** The other changes are
renamed constants and variables, constants moved to `GDConsts`, DAX header fields read by offset instead of
through a record, and reformatting.

| Routines | Result | C# today |
| --- | --- | --- |
| `ExpandPicFrames` | Differs: 255 frames | `DaxPictureCodec` (Partial) |
| `AllocPic`, `FreePic` | Differs: 255 frames | none |
| `LoadPic` | Same; header read by offset | `DaxPictureCodec` (Partial) |
| `ComputeMask`, `SrcNibble`, `BlitTileCell`, `BlitTileClipped` | Same | `PictureRasterService` in part |
| `MirrorBits`, `MirrorPairs`, `MirrorNibbles`, `MirrorPic` | Same | `PictureRasterService` in part |
| `SetVideoMode`, `RestoreVideoMode`, `GrabPic`, `ShowPic`, `FlushView`, `RemapPic`, `FillPicRect` | Same | MonoGame renderer in part |
| `BlitCell*`, `BlitClipped*` (9 external) | Declarations only; assembly not compared | none |

Both units have the same 28 routines. Per-routine status is in `docs/krynn/cok/pascal-routine-mapping.csv`.

## The 255-frame difference

An image's frame count is one byte.

| Step | CoK | DKK |
| --- | --- | --- |
| `AllocPic` and `FreePic` size | `count` frames | 256 frames when `count` is 255 |
| `ExpandPicFrames` | Expands `count` frames | Expands 256 when `count` is 255 |

`DaxPictureCodec` reads `count` frames, which is the CoK behavior. Whether either game's data has a picture with
255 in this byte was not checked.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| B-1 | A frame count of 255 | 255 frames | 256 frames | |

This is how each game's picture files are read, so it matters only if a file uses the value.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| B-D1 | `ExpandPicFrames` reads the frame count through `pic` before checking it for nil | DKK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |

## Implications for sharing

One picture codec and one set of raster operations can serve both games. The video memory code is DOS-specific
and has no counterpart to port.

## Not compared

`blit.asm` (the two files differ in layout throughout; see [README.md](../README.md)) and the callers. A difference
in the blitters would not show in this comparison.
