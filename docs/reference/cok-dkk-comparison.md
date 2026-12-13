# Champions of Krynn and Death Knights of Krynn: comparison and port plan

## Scope and conclusions

This compares the tracked source trees at these specific revisions:

- [Champions of Krynn (CoK), DOS v1.2](https://github.com/talonius/champions-of-krynn/tree/bc5b8679b5ba2b5effa686de2ae07143c7019812)
  (`bc5b8679b5ba2b5effa686de2ae07143c7019812`).
- [Death Knights of Krynn (DKK), DOS v1.1](https://github.com/talonius/death-knights-of-krynn/tree/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7)
  (`0ae5c4a3c29ecc90c3dc7636b9609381260f98f7`).

Both repositories describe reverse-engineered reconstructions, not clean-room
engines, and say their builds reproduce the corresponding releases. Those are
the maintainers' claims; this comparison did not build or run either original.
The repositories state that visibility of their derived source is not an
open-source license grant. Assess rights before redistributing source or game
material. Neither repository includes the original game data. See their
[CoK README](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/README.md)
and [DKK README](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/README.md).

**Bottom line:** the games have strongly related architecture and many
similarly named subsystems, making selective reuse worthwhile. They are not
interchangeable versions of one ruleset: character and save formats, script
commands, progression, and game services differ. A shared file name, identical
constant, or successful parse is not proof of equivalent behavior. Keep the
existing CoK implementation intact while adding DKK-specific rules and
formats; extract common code only after comparing both behaviors.

This is a complete **tracked-file inventory**, not an exhaustive semantic
description of every changed routine. The detailed findings below are
source-level observations, not runtime verification. Changed units that have
not been individually audited remain open work.

## What is the same, and what is different?

| Area | Source observation | Consequence for the port |
|---|---|---|
| Overall organization | Both trees contain units for character creation, camp, combat, AI, maps, ECL scripts, magic, inventory, saves, graphics, and sound. Many corresponding unit names match, but nearly all common files differ byte-for-byte. | Use the CoK port as a map of candidate abstractions, not as a DKK implementation. Compare algorithms and boundary cases before sharing them. |
| Progression and spells | CoK's progression type has levels 2-12 and five spell-level columns; DKK has levels 2-18 and eight columns. The tables have 10 and 11 rows respectively. For example, the first row allows level 9 at 250,000 XP in DKK; the corresponding CoK entry is `-1`. The DKK table contains higher-level values, but its storage dimensions alone do not establish every playable class's maximum. [CoK types](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/types.pas#L72), [CoK table](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/gdconsts.pas#L1041), [DKK types](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/types.pas#L245), [DKK table](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/gdconsts.pas#L2171). | Separate progression, spell lists, limits, and eligibility by game; test table indexing and boundaries for both. Do not silently enlarge or overwrite the CoK tables. |
| Character and save files | CoK writes character `.who`, `.stf`, `.sfx` files and `SAVGAMx.DAT` with `.sav` members. DKK uses `.pc`, `.wiz`, `.jnk`, `.eff`, `SAVGAMx.PTY` with `.gam` members, and a per-slot vault file. Its spell block is separate from the character record. [CoK save/load](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/saveload.pas#L31), [DKK save/load](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/saveload.pas#L1). | Implement distinct codecs and explicit game/version selection. Similar file stems do not make binary layouts compatible. Validate lengths, references, missing companions, and safe output paths. |
| Import from CoK | DKK offers CoK as a load source. Its conversion reads a 409-byte CoK character, moves selected fields, builds a separate spell block for applicable classes, adjusts age by race, and skips item types 42, 47, 58, 60, 63, 69, and 72. Its CoK party-save path reads vault funds and member names at specific offsets rather than restoring CoK world zones as a DKK world. [Conversion](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/saveload.pas#L436), [item filtering](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/saveload.pas#L507), [party import](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/saveload.pas#L705). | Treat transfer as an explicit, potentially lossy conversion, not a save-file rename or full world migration. Audit the rest of the import path, including NPC handling and effects, before claiming complete compatibility. Show the user what is discarded or changed; keep the input untouched. |
| Vault | DKK has a `Vault` unit: the party can pool money, take stored treasure, and use inventory; vault contents are persisted using a temporary file and per-save-slot file. ECL can invoke it when a zone requests it. No matching CoK `vault.pas` exists. [Vault](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/vault.pas#L1), [ECL entry](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/eclvm.pas#L966), [vault save](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/saveload.pas#L955). | Add a DKK-owned vault state and persistence flow with synthetic tests for slot changes, funds, items, and interrupted writes. Do not assume CoK pooled treasure already supplies this feature. |
| ECL scripting | The same opcode can mean different things: `$22` is party-surprise calculation in CoK but a yes/no prompt in DKK; `$29` is CoK's encounter menu but a no-op in DKK; `$3C` is a no-op protection command in CoK but loads shop stock in DKK. [CoK `$22`](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/eclvm.pas#L847), [CoK `$29`](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/eclvm.pas#L1232), [CoK `$3C`](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/eclvm.pas#L1827), [DKK commands](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/eclvm.pas#L124). | A DKK script must never use CoK's opcode table by default. Compare every opcode, its operand decoding, branches, and side effects; share interpreter mechanics only where established equivalent. Fail explicitly on unsupported commands. |
| World memory | Both sources describe zones 0-3 and similar script address ranges, but CoK's zones 0-2 are declared as word arrays, while DKK's corresponding zone views use byte arrays and different named offsets. DKK names `vaultFunds` and `enterVault` in zone 0. [CoK zones](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/types.pas#L462), [CoK address constants](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/includes/c_gbvm.pas#L6), [DKK zones](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/types.pas#L325). | Address interpretation and serialized sizes need game-specific investigation; identical-looking addresses do not establish identical byte offsets or save layouts. Preserve unknown fields. |
| Archives and assets | Both `daxio.pas` units describe indexed, run-length-compressed DAX entries with offsets and decoded/compressed sizes. The routines and asset consumers still differ; neither source repository supplies game assets. [CoK DAX](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/daxio.pas#L84), [DKK DAX](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/daxio.pas#L88). | The existing bounded `ModernGoldBox.Formats` DAX reader is a candidate for reuse, not a confirmed DKK decoder. Compare directory and RLE edge cases and test synthetic data before using it with DKK resources. Keep asset paths and payloads game-specific. |
| Music and sound | DKK has `music.pas` and `musdrv.pas`; its music code loads `MUSIC.DAX` and switches between a music driver and sound-effects driver. CoK instead has a separate `sndload` unit; both have other sound code. [DKK music](https://github.com/talonius/death-knights-of-krynn/blob/0ae5c4a3c29ecc90c3dc7636b9609381260f98f7/src/music.pas#L1), [CoK sound loader](https://github.com/talonius/champions-of-krynn/blob/bc5b8679b5ba2b5effa686de2ae07143c7019812/src/sndload.pas). | Share audio interfaces where suitable, but investigate and implement DKK music data and playback independently. Original driver execution is not a native implementation. |
| Combat, magic, maps, UI | Corresponding units exist, but their contents differ in every matched file in these groups. This inventory does not establish which individual combat rules, spells, enemy AI, map rules, menu flows, or visual formats actually changed. | Audit source per feature and add DKK-specific expectations before moving any CoK rule into a common project. Similar names and existing CoK test success are insufficient. |

## Tracked-file inventory

At the pinned revisions CoK has **82** tracked files and DKK **83**: 75 paths
occur in both, of which **4 are byte-identical** and **71 differ**. Seven
paths occur only in CoK and eight only in DKK. These are path and exact-byte
counts, not measurements of functional similarity. Changed comments,
formatting, renamings, and reconstruction annotations also count as changes.

Reproduce the inventory with clean checkouts at the pinned revisions:

1. Use `git ls-files -z` in each checkout to obtain tracked paths.
2. Compare the path sets and compare raw bytes of each common tracked file.
3. Use `git diff --no-index -- <cok-file> <dkk-file>` for an individual
   common path. Inspect routines and callers before interpreting a textual
   difference as a gameplay change.

**Identical common files:** `.gitattributes`, `.gitignore`,
`src/includes/c_race.pas`, `src/includes/c_sound.pas`. Identical include
files alone do not prove all race or sound behavior is identical.

**Only CoK:** `src/debug.pas`, `src/sndload.asm`, `src/sndload.pas`,
`src/includes/c_gbvm.pas`, `c_init.pas`, `c_item.pas`, `c_screen.pas`
(the last four under `src/includes/`).

**Only DKK:** `src/vault.pas`, `src/music.pas`, `src/musdrv.pas`,
`src/includes/c_music.pas`, and `twin/band-fit.md`, `twin/dkk10-v-dkk11.json`,
`twin/dkk10-v-dkk11.md`, `twin/pair-matrix.json`. The `twin/` files concern
DKK versions, not a direct CoK-vs-DKK gameplay comparison.

**Changed common files, grouped by responsibility** (each name below is a
file in `src/`, except where a directory is specified):

- Repository/build: `README.md`, `build.sh`, `build/BUILD.BAT`, and
  `src/TPC.CFG`. Compare build metadata separately from game behavior.
- Data and rules: `types.pas`, `gdconsts.pas`, `gdvars.pas`, `chargen.pas`,
  `charhlp.pas`, `classcal.pas`, `magic.pas`, `effhndlr.pas`, `fxengine.pas`,
  `money.pas`, `shop.pas`, `temple.pas`, `camp.pas`, `viewchar.pas`.
- Combat and movement: `combat.pas`, `combatst.pas`, `cbtacts.pas`,
  `cbtmap.pas`, `combatai.pas`, `postcbt.pas`, `pathing.pas`.
- World and scripts: `eclvm.pas`, `eclmenu.pas`, `explore.pas`,
  `mapcurs.pas`, `maptiles.pas`, `mapview.pas`, `view3d.pas`,
  `gametime.pas`.
- File and startup services: `daxio.pas`, `saveload.pas`, `gameboot.pas`,
  `gameinit.pas`, `gameio.pas`, `fixmain.pas`, `intro.pas`, `copyprot.pas`,
  `heaperr.pas`, `emptyc.pas`, `modeinit.pas`.
- Display and input: `blit.asm`, `blit.pas`, `border.pas`, `menucore.pas`,
  `portrait.pas`, `sym8x8.pas`, `textrend.asm`, `textrend.pas`,
  `joystick.asm`, `joystick.pas`, `mouse.pas`, `sounddrv.asm`, `sounddrv.pas`.
  Joystick differences are inventory only; joystick support is deferred in
  this port.
- Constants under `src/includes/`: `c_class.pas`, `c_cond.pas`, `c_dir.pas`,
  `c_effect.pas`, `c_ega.pas`, `c_ifc.pas`, `c_keys.pas`, `c_npc.pas`,
  `c_side.pas`, `c_spell.pas`, `c_stat.pas`, `c_status.pas`, `c_terr.pas`,
  `c_video.pas`.

The grouped list identifies investigation targets; it does not assert that
every listed file has a distinct user-visible change. Some source-only
features can be moved into another unit in the other game, so a missing path
is not by itself proof that a feature is missing.

## Plan for adding Death Knights

The present codebase is a CoK port, not a completed common engine. Existing
[combat status](../status/combat-port-status.md) and [M7 world/save status](../status/m7-save-world-status.md)
record substantial partial work and no reference-runtime verification. Build
on the stable pieces without treating those statuses as DKK support.

1. **Establish the DKK baseline.** Pin the source revision above, inventory
   its routines and dependencies separately, and identify release-specific
   assumptions. Compare the Pascal records, save order, ECL dispatch tables,
   class/spell/effect/item tables, and startup paths. Record observations,
   unknowns, and focused source citations; do not copy source or game assets
   into the implementation.
2. **Prove infrastructure before sharing it.** Exercise
   `ModernGoldBox.Formats` DAX and little-endian primitives,
   `ModernGoldBox.Engine` deterministic random/grid services, and
   `ModernGoldBox.Presentation` input/display abstractions against DKK
   source-derived synthetic cases. Keep game-specific implementations in
   place until both variants are covered. Avoid a DOS compatibility layer;
   native rules and injectable platform services are the target.
3. **Implement DKK records and character transfer first.** Add separate
   `DeathKnightsOfKrynn.Core` and `DeathKnightsOfKrynn.Formats` projects and
   corresponding tests when the first slice is ready. Derive DKK character,
   spell, item, effect, and progression boundaries from source. Implement a
   read-only CoK import into DKK state, including age, items, spells, effects,
   and NPC rules after auditing the entire path. Provide a conversion report
   and require an explicit safe destination for any resulting save.
4. **Implement DKK party and vault persistence.** Add DKK world and
   `SAVGAMx.PTY`/companion codecs, vault state and slot lifecycle; preserve
   unknown bytes and reject malformed or truncated files. Add synthetic
   round-trip, missing-companion, import, overwrite refusal, and rollback
   tests. Keep CoK and DKK saves explicitly identified and independent.
5. **Port headless game rules in dependency order.** Add creation, training,
   item/economy, spells/effects, camp, and vault before exploration and
   combat. Extract an algorithm to `ModernGoldBox.*` only after side-by-side
   source-derived tests establish the same ordering, limits, randomness and
   side effects; inject game-specific tables and policies where appropriate.
   Preserve and label known source defects.
6. **Add the DKK world and script dialect.** Audit every DKK opcode and its
   operands, memory address mapping, save restoration and resource selection.
   Introduce explicitly selected dialects, independent game state, and
   source-driven tests, including the three conflicting opcodes above.
   Connect maps, scripted interactions and combat only after their inputs and
   outcomes are represented correctly.
7. **Add presentation and composition.** Add DKK-specific screens and
   `DeathKnightsOfKrynn.Presentation` as needed, and select the game explicitly
   in application composition. Reuse generic rendering and input primitives,
   not CoK-specific menus, assets or sound mappings without proof. Develop
   native music support separately. Use user-supplied assets at runtime.
8. **Validate and track each slice.** Use synthetic fixtures for normal tests,
   malformed-input tests for codecs, and deterministic source-cited scenarios
   for rules. Compare normalized results against the exact DKK reference or
   request user acceptance where execution is unavailable. Test CoK
   regressions whenever shared code changes. Add a separate DKK routine
   mapping and tracker rather than representing DKK progress with the CoK
   tracker; mark only demonstrated behavior implemented or verified.

### First practical slice

Compare the two character records, the complete `LoadChar` conversion, and
party-import code line by line; document their field mappings and loss
conditions. Then implement a bounded, synthetic-fixture-tested DKK character
reader and explicit CoK-to-DKK conversion, without yet claiming complete
world-save, combat, or gameplay support. This establishes the seam most
directly supported by both games' source and avoids changing CoK's behavior.

## Remaining unknowns

- The full semantic diff of all changed units, including class restrictions,
  spells, enemies, combat, presentation, and bug compatibility, has not been
  audited. The inventory above is the worklist, not proof of equivalence.
- DAX, graphics, music, ECL, and save compatibility with actual DKK data have
  not been tested; no original files or runtime traces were used here.
- Original-release variations beyond the two pinned revisions, modern
  distribution patches, and exact toolchain behavior remain unverified.
- This plan does not establish legal permission to distribute derived code or
  assets; use user-owned data and resolve rights independently.
