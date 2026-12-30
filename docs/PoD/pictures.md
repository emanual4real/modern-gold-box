# Pools of Darkness pictures

Read by `PoolsOfDarkness.Formats.Graphics.PoolsPictureReader`. The layouts come
from the Ghidra output in `origin source/pools-of-darkness/` (not in git) and
were checked on 2026-12-30 against every picture block of the shipped game,
each of which is used to its last byte. The containers are ordinary `.DAX`
archives. Words are little-endian.

## Still pictures

`8X8D*`, `BACK1`, `BIGPIC1`, `BORDERS`, `CBODY`, `CHEAD`, `COMSPR`, `CPIC1`,
`CURSOR`, `DUNGCOM`, `SKYGRND`, `TITLE`, `WILDCOM`. Loader: `res_01C3`,
11c3:00b9. Block 201 of `8X8D0` is the font, not a picture.

| Bytes | Field |
|---|---|
| 1, 1 | Height in pixels; width in 8-pixel cells |
| 2, 2 | X and Y origin |
| 2 | Frame count |
| 1, 1 | First palette color; color count minus one |
| count × 3 | Palette, 6-bit VGA values |
| count ÷ 2 | Color table for the non-VGA modes |
| 4, or 32 | Skipped; 32 when the colors are 32 to 143 |
| rest | Frames, one byte per pixel |

## Animated pictures

`PIC1`, `SPRIT1`. Loader: `ovl29` entry 2.

| Bytes | Field |
|---|---|
| 2, 2, 2, 2 | Height, width in cells, X and Y origin |
| 1 | Last frame number, at most 8 |
| 1, 1 | First palette color; color count |
| count × 3 | Palette |
| count ÷ 2 | Color table |
| 4 | Skipped |
| 1, 1 | Key frame; frame shown after the last |
| 3 per frame | Packed size (word), delay (byte) |
| rest | Packed frames |

- **Packing** (1111:014f): a control byte n up to 127 copies n + 1 bytes;
  otherwise the next byte is repeated 257 − n times. `.DAX` repeats 256 − n.
- **Differences** (1111:0127): every frame but the key frame is XORed with it.
- **Delay** (`ovl27`): multiplied by ten before comparison with the elapsed
  time. The time unit is not confirmed. A delay of 99 stops the animation.
- **Sprites:** the game swaps pixel values 0 and 13 and uses 13 as transparent.

## Open

- Each block sets only part of the 256-color palette. Where the other colors
  come from has not been traced.
- How still pictures mark transparent pixels has not been traced.
- `FINAL.BMA`, `INTRO.BMA` and the `.ACF` files are not examined.
