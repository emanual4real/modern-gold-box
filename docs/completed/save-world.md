# M7 world/save compatibility: completed work

Related: [pending](../pending/save-world.md), [evidence](../reference/save-world-evidence.md).

## Scope

M7 connects original-format world state to the active native session:

- `SAVGAMx.DAT` load restores Zone 0/1/2 bytes, source map metadata, wall
  slots, interface state, party and all seven clock words;
- a `CampSession` owns one `KrynnWorldState`;
- every exploration ECL session uses the same `GbvmMemory`, which is a view
  over the `KrynnWorldState` zone storage, so script writes and Camp changes
  land in one copy and persist across script loads;
- map movement/facing and interface state synchronize back into world state;
- ECL `DAMAGE` applies to the shared party used by save state.
- ECL `ROB` updates the same party money and inventory before persistence.
- ECL `TREASURE` retains source money and random/fixed item state.
- named Zone 1 combat registers survive save/reload and ECL/combat handoff.

## Clock

The source has no clock apart from the seven Zone 0 words at `0x18C`-`0x198`
(`gametime.pas:201-208`). `CampSession` binds its `GameClock` to
`KrynnWorldState.ClockStorage` whenever a world state is attached
(`RestoreWorldState`, `AdoptNewGameWorld`, or `RestoreModernState` with a
world present). A bound clock reads and writes those words on every access, so:

- `KrynnSessionSaveMapper.ToSession` (JSON slot load; formerly `LegacyGameSaveReader`) restores tick, minutes, tens, hours, days, months and
  years;
- `KrynnSessionSaveMapper.FromSession` (formerly `LegacyGameSaveWriter`) saves them with Zone 0, so the day, month and year
  advance across a save and reload;
- every advance (camp, exploration, ECL, combat) updates the zone words, and a
  script that writes them changes the live clock.

Tests: `GameClockTests` (binding), `CampSessionTests` (zone words during play),
`KrynnWorldSaveTests` and `M7WorldSaveAcceptanceTests` (round trip with nonzero day, month and year).

## Behavior covered

Focused synthetic tests cover:

- exact zone byte round-trip through `GbvmMemory`;
- sharing one memory object across ECL sessions;
- legacy reader attachment of world zones and map/wall metadata;
- original DAT + companion save writing;
- reload of the written save;
- journaled original-save replacement with automatic read/write recovery,
  including rollback after a mid-commit failure;
- successful original-save writes and loads delete verified matching
  name-derived standalone WHO/STF/SFX copies for each party member;
- overwrite conflict and protected-directory refusal;
- automatic `PartySaveService` routing to original format when world state is
  active.
- ECL DAMAGE whole-party, current, random, save, and no-attacker branches.
- ECL DAMAGE acknowledgement, source target-roll order, and in-play party
  defeat across initial, movement, pre-camp, and resumed combat scripts;
  a surviving party resumes the script, while a destroyed party returns to
  the empty menu after acknowledgement.
- ECL ROB retained-fraction money and weight-adjusted item removal branches.
- ECL TREASURE seven-money, fixed-block, and `$80+n` random-item branches.
- repeated ECL TREASURE item results accumulate in source prepend order and
  are consumed once by MonoGame post-combat XP/loot handling;
- combat distance, morale, result, defeated-creature count, movement lock, search,
  surprise, attacked-ally, and party movement modifier words;
- movement-triggered ECL and paused combat resume use the shared world memory;
- paused NEW ECL transitions resume the remaining Initial/VmRun/Search
  entry-point sequence, including a nested NEW ECL requested after a prompt;
- ECL setup/approach/surprise/combat writes into shared Zone 1 memory;
- restored encounter distance/surprise preload plus morale/movement combat
  inputs;
- source combat-result values for ordinary victory, enemy escape, party
  defeat, and party flight, and the defeated-creature count;
- Zone 0 `mirrorDuel`/XP-withhold state reaches synchronous and MonoGame
  post-combat award logic and selects a bank-withdrawal summary;
- synchronous ECL combat and MonoGame post-combat share the same
  source-derived XP award path before creature cleanup;
- defeated nonparty coins and source-ordered unequipped item copies feed
  post-combat XP in both combat paths; the no-combat-items register
  suppresses item collection without suppressing money;
- okay NPCs receive source-weighted treasure cuts before summary display;
  synchronous combat and MonoGame retain the resulting remainder and
  recipient messages;
- post-combat loot state transfers requested coins or an unequipped item copy
  to the selected party member, rejects overloaded/uncataloged item transfers,
  and exposes source pool/share operations; MonoGame provides numeric coin
  amount entry plus character/item selection and an abandon-treasure
  confirmation; Detect Magic consumes the first eligible memorized spell and
  marks plus/save-bonus/cursed loot with the source `* ` prefix;
- source-ordered party effect removal, hostile party-member cleanup, revive-zone
  and injectable duel results; destroyed parties stop ECL while a nonfatal
  revive-zone loss can still report `$80` and continue;
- post-combat zone flag resets, with the demo early-exit exception;
- disarmed weapons banked during combat are restored to their owners before
  post-combat resolution completes;
- first-removed-creature bank flag ordering and preservation in live, headless,
  and demo handoffs, including an ECL read and synthetic save/reload;
- destroyed-party combat stops the paused ECL script, returns to an empty
  main menu and resets the active world; a revived party reporting `$80`
  instead resumes the script and keeps its world. Demo returns to its title
  sequence separately;
- a synthetic load, movement, ECL event, combat, camp, save and reload flow,
  including restored search state and combat settings;
- restored `moveLocked`/search behavior and original `prevEcl` ID/wall-set
  resource selection.
- one real DOS Slot A snapshot loaded from a disposable copy and round-tripped
  with exact normalized zone/map/wall/party/combat state. The retained
  acceptance evidence is below under "Slot A acceptance evidence."
- MonoGame can begin directly from an original A-J slot with
  `--load-slot`/`--save-directory`; restored state uses the selected save
  directory for subsequent party saves and derives its previous ECL script.

All fixtures are synthetic; no decoded original save or character payload is
stored in the repository.

## Routines

| Routine | C# owner |
|---|---|
| `saveload.LoadChar` | `CharacterSaveReader`, `OriginalCharacterReader`, `KrynnSessionSaveMapper`, `LoadedCharacterRecalculation` |
| `saveload.ScanSaveFiles` | `CharacterSaveReader.Discover`, `PartySaveReader.Discover` |
