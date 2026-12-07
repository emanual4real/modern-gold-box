# M7 World/Save Compatibility Status

## Scope

M7 connects original-format world state to the active native session:

- `SAVGAMx.DAT` load restores Zone 0/1/2 bytes, source map metadata, wall
  slots, interface state, party, and clock;
- a `CampSession` owns one `KrynnWorldState`;
- every exploration ECL session uses the same `GbvmMemory`, so zone mutations
  persist across script loads;
- map movement/facing and ECL writes synchronize back into world state;
- saves with active world state write original DAT plus
  `CHRDAT{slot}{n}.SAV/STF/SFX`.
- ECL `DAMAGE` applies to the shared party used by save state.
- ECL `ROB` updates the same party money and inventory before persistence.
- ECL `TREASURE` retains source money and random/fixed item state.
- named Zone 1 combat registers survive save/reload and ECL/combat handoff.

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
  with exact normalized zone/map/wall/party/combat state. The evidence,
  hashes, and remaining byte-level gaps are recorded in
  [M7 Slot A acceptance evidence](./m7-slot-a-acceptance.md).
- MonoGame can begin directly from an original A-J slot with
  `--load-slot`/`--save-directory`; restored state uses the selected save
  directory for subsequent party saves and derives its previous ECL script.

All fixtures are synthetic; no decoded original save or character payload is
stored in the repository.

## Remaining

The bytes outside currently named fields remain opaque and preserved:

- semantic interpretation of full Zone 0/1/2 register sets;
- production picture/interface/encounter-resource restoration from all saved
  IDs (GEO, previous ECL, and wall sets are now restored by the MonoGame
  startup path);
- ECL damage now carries per-character hit/death messages through pauses and
  movement-event presentation; exact death-message timing and broader callback
  families, plus NEW ECL graphics/interface redraw details, remain;
- ECL ROB unavailable catalog/unsupported-special-item callback paths;
- remaining post-combat cleanup, including demo-duel handling;
  the reconstructed source never assigns `duelFlag` nonzero: only
  `gameinit.pas:166,276` clears it and `eclvm.pas:994` clears it again.
  The state remains injectable but no production activation is justified by
  current evidence;
- a bounded original-runtime movement/ECL/combat/camp/reload sequence and
  version/migration behavior.
- a surviving-combat post-combat/save/reload sequence; the first original
  encounter killed the party and correctly returned to an empty main menu.

No M7 status should be called **Verified** until a disposable original save is
loaded, advanced through movement/ECL/combat/camp, saved, reloaded, and compared
as normalized state.

## Remaining acceptance handoff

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
