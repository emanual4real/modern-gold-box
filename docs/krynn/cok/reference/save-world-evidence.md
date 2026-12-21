# M7 world/save compatibility: source and acceptance evidence

> **Historical (2026-12-20).** This evidence was gathered with the original-layout save reader and
> writer and `tools/InspectLegacySave`, all removed by user decision. The port now saves JSON; see
> [save-format-inventory](../pending/save-format-inventory.md). The command below no longer runs.

Related: [pending](../pending/save-world.md), [completed](../completed/save-world.md).

## Source evidence

- `saveload.pas:625-713` defines original load order and restoration;
- `saveload.pas:759-818` defines original DAT/character write order and
  `CHRDAT{slot}{n}` naming;
- `saveload.pas:793-798` updates game-delay/picture/current-disk words before
  writing Zone 0/1/2;
- `types.pas:475-481` maps clock words at save-zone byte offsets.
- `postcbt.pas:527-539` sets Zone 0 `bankFlag` only if the first removed
  creature is out of play; otherwise its prior word is unchanged.
- `postcbt.pas:47-109` gathers defeated hostile money/items in source prepend
  order and adds their value before dividing combat experience.
- `postcbt.pas:561-610` removes weighted NPC shares from each coin type after
  XP calculation; the original Byte quotient is preserved.
- `eclvm.pas:1516-1520,1560-1574` rolls a target before the
  non-area damage branches, checks all party members' in-play flags, and
  pauses after damage, displaying a death message when nobody remains in play.
- `eclvm.pas:2005,2144-2152` stops ECL on party destruction, exits the
  exploration loop, and removes remaining party creatures; `fixmain.pas:131-135`
  then resets the game before returning to the main menu. `gameinit.pas:240-246,266-274`
  resets world zones and party state.

## Slot A acceptance evidence

### Scope

- Original DOS v1.2 Slot A from the disposable DOSBox working copy.
- The source copy was hashed before and after inspection and remained
  unchanged.
- Only a disposable file copy was loaded and re-saved.
- This is a real-save load/round-trip observation, not original-runtime
  movement/ECL/combat acceptance.

### Reproduce

Copy `SAVGAMA.DAT` and its `CHRDATA1` through `CHRDATA6` companion files to a
disposable directory, then run:

```sh
dotnet run --project tools/InspectLegacySave -- \
  /tmp/slot-a-copy /tmp/slot-a-modern
```

Inspect stdout for normalized state and stderr for semantic round-trip checks.

### Observed state

The reader decoded six in-play characters at:

- map `7,13`, facing `0`, current disk `1`;
- clock hour `5`;
- previous ECL `17`;
- game delay `2`;
- empty combat result/defeated count/bank flag;
- 3D view off, pictures and animations on.

All seven semantic checks passed:
`zone0`, `zone1`, `zone2`, `map`, `walls`, `party`, and `combat`.

### Byte-level gaps

Normalized state was stable, but the native writer did not reproduce the
original files byte-for-byte:

| File group | Differing bytes |
| --- | ---: |
| `SAVGAMA.DAT` | 205 |
| Character `SAV` files | 10-18 each |
| Character `STF` files | 17-96 each |
| Present `SFX` files | 2-4 each |

The DAT differences begin in the `String[40]` character-name table and its
unused trailing bytes. SAV/STF/SFX differences are in preserved fields that
are not currently represented in normalized state.

### Source hashes

The inspected source set was:

```text
4a2092916e5d7a678a35f0e31ae27b71fabb2229607aa945fd20418a59673e40  CHRDATA1.SAV
57fa387f1d449ce72166471d7bcc5948b8d9496ee4d472ffd6122dea02bacac4  CHRDATA1.STF
b5659bfdf51235ba1a052cb0fa3ac237d89b8721e10413bf7472ffc4aeb495ca  CHRDATA2.SAV
1b2c9fea1efb979aea6a23e41e90f2adbf6ffc6c43092b503f377e9ab327711d  CHRDATA2.SFX
8d9c016cc3adf5adf880544d63f90c03366b9490ee1ceae168d30ed2d7c828b8  CHRDATA2.STF
613a50d1357f994cbe9a7ca3a428ddec53e6cebe0493e35d7f1f6b27f398ed6f  CHRDATA3.SAV
34d689285f1e5bd6fe9b4aaecbf4d1f8d6b02b62f84268b5a296c57e545e9dab  CHRDATA3.SFX
369ade0726f074caa9f92dc94a03d0e7ae8d14900bb3bc7c7e2402ae8b9d1112  CHRDATA3.STF
38ca860571eb5cf55be7a87f053883cd26b8d0964fd3ad43d7a26d84fd45237f  CHRDATA4.SAV
6eb0e381a0eab54d3325f650ad7e0253d835f4eb072f08a268ff051186560fff  CHRDATA4.SFX
ec8e50064fd8fcd8e1189441cda1ffb9ff5526f82b1dad7f2a0db5eab0434074  CHRDATA4.STF
e7f1b9d2ae3193a4dfbff6e9c74b5d0966de89fa043da151c36b3ea417a2d587  CHRDATA5.SAV
0c0020e2d0ebb1e02839caf9510ef1ba39c3265059bd626a9a5635ee4829088c  CHRDATA5.STF
f9f42bfbb57cee693dd354279066baade589b4cea302713c78f1d61be2cf8e49  CHRDATA6.SAV
60b6540800523f1f39b249b956f96a1fe05dc5c1a357db98111144533540ec47  CHRDATA6.STF
5bad64e00272fe4f812119d7b267ee377264bb06dc1fe015a4d82deceb5b3f56  SAVGAMA.DAT
```

### Modern MonoGame Slot D

The modern port loaded original Slot C with `--load-slot C`, displayed the
source overland picture, and saved Slot D. It preserved map `7,13`, previous
location `3`, interface state `2`, previous ECL `16`, all party members,
clock, walls, combat registers, and bank flag. The native inspector loaded the
result and passed all seven normalized checks.

### Original-runtime Slot C continuation

The historical runtime loaded Slot A, left town, declined entry, camped
without moving, saved Slot C, then loaded it again and returned to the overland
`Move / Encamp` state. Compared with Slot A, only these normalized fields
changed:

| Field | Slot A | Slot C |
| --- | ---: | ---: |
| Previous location | 4 | 3 |
| Interface state | 0 | 2 |
| Previous ECL | 17 | 16 |

Slot C's `SAVGAMC.DAT` hash was:

```text
e85d7378497f231fb5c4487358f960812f3685c24bfacb9001e6fdad1f15ceed
```

This strengthens original-runtime load/camp/save/reload evidence, but the
overall state remains Partial because no surviving post-combat transition was
captured and a bounded movement/ECL/combat/camp sequence is still required.
