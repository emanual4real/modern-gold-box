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

- [x] Year 256 (decided 2026-12-20: fix the source defect; `GameClock.cs`
      now carries a `SOURCE DEFECT:` comment). The port wraps the year to 0 and ages the party once. The
      source never lowers the year, so every later `ValidateClock` call ages
      the party again (`gametime.pas:169-181`). Documented as a `SOURCE DEFECT` in
      `GameClock`; practically unreachable.

### 2. Byte-level fidelity

**Obsolete (2026-12-20):** the port no longer writes original-layout saves, so byte-level
comparison of `SAVGAMx.DAT` and character files no longer applies. The list below is history.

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
- [x] `DeleteCharacterFiles` (Partial): the deliberate safeguards are kept
      (decided 2026-12-20).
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
- [ ] `CheckSaveDir`, `CStrToStr` (Not started): `CheckSaveDir` mixes floppy
      prompts with save-directory setup; `CStrToStr` decodes saved names
      (saveload.pas:148). Confirm what `PartySaveReader` covers.
- [x] `PrimeSaveLoad`: Not applicable (2026-12-20); overlay priming.

### 6. Acceptance

- [ ] Original-runtime movement/ECL/combat/camp/save/reload sequence, a surviving
      post-combat save and reload, and the comparison procedure: moved to
      `User Acceptance.md` (Pending DOS acceptance, Save and reload).

### 7. Quick save and quick load (TODO, added 2026-12-23)

DKK has a quick save (F5 save, F7 load, `dkk-quicksave.json`, a separate file outside slots A to J) and its party menu's Load
lists "Quick" after the slot letters when the file exists (user decision 2026-12-23). CoK has none yet.

- [ ] Camp-only quick save: a fixed file name beside `KrynnSaveFileNames.Slot` (for example `quick.cok-save.json`), F5 and F7 in the
      CoK host, written through the same `SaveParty` path, and "Quick" in the startup menu's Load Saved Game when the file exists.
      Tests as for DKK (`CampMenuTests.PartyMenuLoadOffersQuickWhenAQuickSaveExists`). Estimate: a few hours.
- [ ] Decide whether a quick save may be made outside the camp (exploration, a fight). That needs a full snapshot of the exploration,
      script and combat state, which has not been checked, and it skips the camp's rule-book check (camp.pas:1161-1166).
- [ ] Optional: share the slot and quick-name rules in `Krynn.Core` once both games have them.
