# M7 Slot A Acceptance Evidence

## Scope

- Original DOS v1.2 Slot A from the disposable DOSBox working copy.
- The source copy was hashed before and after inspection and remained
  unchanged.
- Only a disposable file copy was loaded and re-saved.
- This is a real-save load/round-trip observation, not original-runtime
  movement/ECL/combat acceptance.

## Reproduce

1. Copy `SAVGAMA.DAT` and its `CHRDATA1` through `CHRDATA6`
   `SAV/STF/SFX` companions to a disposable directory.
2. Run:

   ```sh
   dotnet run --project tools/InspectLegacySave -- \
     /tmp/slot-a-copy /tmp/slot-a-modern
   ```

3. Inspect stdout for normalized state and stderr for the semantic round-trip
   checks.

## Observed state

The reader decoded six in-play characters at:

- map `7,13`, facing `0`, current disk `1`;
- clock hour `5`;
- previous ECL `17`;
- game delay `2`;
- empty combat result/defeated count/bank flag;
- 3D view off, pictures and animations on.

The semantic round-trip checks all passed:

```text
zone0=true
zone1=true
zone2=true
map=true
walls=true
party=true
combat=true
```

## Byte-level observation

The normalized state was stable, but the native writer did not reproduce the
original files byte-for-byte:

| File group | Differing bytes |
| --- | ---: |
| `SAVGAMA.DAT` | 205 |
| Character `SAV` files | 10-18 each |
| Character `STF` files | 17-96 each |
| Present `SFX` files | 2-4 each |

The DAT differences begin in the `String[40]` character-name table and its
unused trailing bytes. SAV/STF/SFX differences are in preserved/original
record fields that are not currently represented in normalized character and
item state.

## Source hashes

The inspected source set had SHA-256:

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

The before/after hash lists were identical.

## Conclusion

M7 **passed real-save load and normalized round-trip checks** for this Slot A
snapshot. It remains **Partial**, not Verified, because:

- byte-identical original-record preservation is not yet established;
- movement/ECL/combat/camp was not performed in this first capture;
- no historical-runtime versus modern-runtime sequence comparison has been
  completed;
- duel activation still lacks source evidence.

The smallest next experiment is to use this copied save as the baseline, make
one bounded original-runtime move/camp/combat sequence, capture Slot B and the
audio trace, then reproduce and compare the normalized state with the same
tool.

## Modern MonoGame Slot D

The modern port loaded original Slot C with `--load-slot C`, displayed the
source overland BIGPIC, and saved Slot D into the configured DOS save
directory. The corrected run preserved:

- `MapState 7,13`, matching original Slot C;
- overland cursor state separately in Zone 0;
- previous location `3`, interface `2`, previous ECL `16`;
- all six party members, clock, walls, combat result/count, and bank flag.

The native inspector loaded the resulting Slot D and its second round-trip
passed all seven normalized checks. This exposed and fixed an integration bug
where the camp adapter initially ignored `--save-directory`, plus a state bug
where the overland cursor was written into `MapState`.

## Original-runtime Slot C continuation

On 2026-12-07, the disposable working copy was run through this bounded
historical sequence:

1. Load Slot A.
2. Begin adventuring.
3. Leave the town and decline entry.
4. Choose Encamp without moving.
5. Save Slot C.
6. Quit to DOS, restart, load Slot C, and begin adventuring.

The historical runtime returned to the overland `Move / Encamp` control state.
Slot C was copied outside the DOS working directory and loaded by
`InspectLegacySave`.

Compared with Slot A, the normalized state changed only:

| Field | Slot A | Slot C |
| --- | ---: | ---: |
| Previous location | 4 | 3 |
| Interface state | 0 | 2 |
| Previous ECL | 17 | 16 |

The six-member party, clock, map `7,13`, facing, walls, combat registers,
bank flag, money, inventory counts, HP/status, and Zone 0/1/2 payloads remained
stable across this load/camp/save/reload sequence.

A native load/re-save/reload of Slot C passed the same seven semantic checks:
`zone0`, `zone1`, `zone2`, `map`, `walls`, `party`, and `combat`.

Slot C's `SAVGAMC.DAT` hash was:

```text
e85d7378497f231fb5c4487358f960812f3685c24bfacb9001e6fdad1f15ceed
```

This strengthens M7 original-runtime evidence, but the overall state remains
**Partial**: the combat branch immediately before this continuation defeated
the party and returned to an empty main menu, so no surviving post-combat
combat/save/reload transition was captured in one sequence. The SDL disk-audio
attempt also aborted the emulator process; this successful continuation used
dummy audio.
