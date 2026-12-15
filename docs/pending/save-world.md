# M7 world/save compatibility: pending work

Related: [completed](../completed/save-world.md), [evidence](../reference/save-world-evidence.md).

## Remaining

Original-format saving is **Partial**: saves with active world state write
the original DAT plus `CHRDAT{slot}{n}.SAV/STF/SFX`, but not byte-for-byte
(see the [evidence](../reference/save-world-evidence.md#byte-level-gaps)).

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
