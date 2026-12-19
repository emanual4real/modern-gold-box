# M7 world/save compatibility: pending work

Related: [completed](../completed/save-world.md), [evidence](../reference/save-world-evidence.md).

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept until it
moves to the completed doc.

## Summary

M7 is done when a disposable original save is loaded, advanced through
movement, ECL, combat and camp, saved, reloaded, and compared as normalized
state. Original-format save and load are **Partial**, and no M7 status is
**Verified**. Saving writes the original DAT plus
`CHRDAT{slot}{n}.SAV/STF/SFX`, but not byte-for-byte.

## Tasks

### 1. Clock

The source keeps seven clock words in Zone 0, at bytes `0x18C`-`0x198`: tick,
minutes, tens of minutes, hours, days, months and years (`gametime.pas:195-209`,
`types.pas:218`). The clock work is done; see
[completed](../completed/save-world.md#clock). What remains:

- [ ] Year 256: the port wraps the year to 0 and ages the party once. The
      source never lowers the year, so every later `ValidateClock` call ages
      the party again (`gametime.pas:169-181`). Marked `PORT DEFECT` in
      `GameClock`; practically unreachable.

### 2. Byte-level fidelity

From the [Slot A comparison](../reference/save-world-evidence.md#byte-level-gaps):

- [ ] `SAVGAMA.DAT`, 205 differing bytes, starting in the character-name table
      and its unused trailing bytes.
- [ ] Character `SAV` files, 10-18 bytes each.
- [ ] Character `STF` files, 17-96 bytes each.
- [ ] `SFX` files, 2-4 bytes each.
- [ ] Decide whether byte-for-byte output is required or normalized equality is
      enough, and record the decision here.

### 3. World state not yet interpreted or restored

- [ ] Name the remaining Zone 0, 1 and 2 words. Unnamed bytes are preserved.
- [ ] Restore picture, interface and encounter resources from the saved IDs.
      GEO, previous ECL and wall sets are already restored by MonoGame.
- [ ] Version and migration behavior.

### 4. Script effects that change saved state

- [ ] ECL DAMAGE: exact death-message timing and remaining callback families.
- [ ] NEW ECL graphics and interface redraw.
- [ ] ECL ROB with no item catalog.
- [x] Opcodes that can change the party, such as DUMP, now have handlers;
      their leftovers are in [ecl-opcodes.md](ecl-opcodes.md).
- [ ] Remaining post-combat cleanup. The demo-duel branch needs no work unless
      evidence appears: nothing in the source sets `duelFlag` nonzero
      (`gameinit.pas:166,276`, `eclvm.pas:994` only clear it).

### 5. `saveload.pas` and reset routines

- [ ] `LoadGame` (Partial): resource restoration, disk-error dialogs.
- [ ] `SaveGame` (Partial): disk-space and error behavior.
- [ ] `SaveChar` (Partial): original name sanitizer, retry prompts, omitting
      empty companion files.
- [ ] `DeleteCharacterFiles` (Partial): decide whether to keep the deliberate
      safeguards.
- [ ] `ComputePartySaveSize` (Partial): original DAT size.
- [ ] `gameinit.ResetGameState` (Partial): reset of graphics, sound, map and
      other runtime state.
- [ ] `LoadCharlist`, `LoadCharIconAnim`, `MergeIcon` (Not started): confirm
      whether existing list and sprite code covers them.
- [ ] `LoadCreatureData` (Not started): likely covered by the creature
      catalog; confirm, then map.
- [ ] `AddCreatureToParty` (Partial): ADD NPC's path
      (`EclPartyEventHandler.AddNpc`); port `LoadIconAnim('CPIC')` (line 590).
- [ ] `AddCharToParty` (Implemented): `Party.Add` raises `Party.SizeWord`,
      zone1^.partySize (GBVM `$7F3E`, line 620); callers select the new
      member (line 606). PORT DEFECT: no order slot (lines 607-619). Open:
      DAMAGE, `combatst.pas`:532, `gametime.pas`:107 and `postcbt.pas`:107
      still read the member count, not the word.
- [ ] `CheckSaveDir`, `CStrToStr`, `PrimeSaveLoad` (Not started): likely Not
      applicable; confirm and record the reason.

### 6. Acceptance

- [ ] Original-runtime movement, ECL, combat, camp, save and reload sequence.
- [ ] A surviving post-combat, save and reload sequence. The first original
      encounter killed the party.
- [ ] Compare the result with the modern path using the procedure below.

## Acceptance procedure

1. Duplicate one user-owned DOS v1.2 save and all companion files into a
   disposable directory; hash the originals before and after the experiment.
2. In the disposable copy, load the save in the historical runtime, perform one
   move, one ECL interaction, one combat, camp once, save, and reload. When the
   host has no audio device, run `tools/run_original_game.py` with
   `--audio-capture /tmp/m7-reference.raw` so the PC-speaker stream is retained
   for later comparison without enabling a fake native audio path.
3. Load the untouched copy in the modern path, reproduce the same synthetic
   input sequence without requiring original pixels, and save to a separate
   output directory.
4. Compare normalized zone bytes, map position/facing, wall IDs/slots, clock,
   party/status/equipment/money, ECL combat result/count, bank flag, and
   selected-character state.
5. Record commands, tool versions, hashes, differences, confidence, and the
   smallest follow-up experiment. This remains **requires user acceptance**
   and is not satisfiable from the synthetic test suite alone.
