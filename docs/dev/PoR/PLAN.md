# Pool of Radiance porting plan

This is the plan for adding *Pool of Radiance* (PoR) to Modern Gold Box with as
little new code as possible. Proposed on 2026-12-27. Status on 2026-12-29: phase 0 is done, phases 1 to 3 are
mostly done, phase 4 is done (the user won and lost fights in the game, 2026-12-29; View, missiles and land fights have not all been
tried), phase 5 meets its "done when" (not tried in the game), phase 6 is partly built (sound effects are in, not compared by
ear; decision D4 is open, and nothing shows yet that the game can be finished), and phase 7 has not started. Open items are in [remaining-work.md](./remaining-work.md).

The source is the decompilation in `origin source/poolrad-decomp/`. Start with
its `docs/design/WHITEPAPER.md`, then `src/`. Routine-by-routine state is in
[pascal-routine-mapping.csv](./pascal-routine-mapping.csv); what the statuses
mean is in [README.md](./README.md).

`CLAUDE.md` applies in full. Where this plan disagrees with it, `CLAUDE.md` wins.

## 1. Starting point

Of the 824 routines in the tracker, 85 need no C#. The other 739 start here:

| Closest existing C# | Routines | What PoR needs |
|---|---:|---|
| `ModernGoldBox.*` | 335 | A host, policy or override |
| `Krynn.*` | 167 | Code moved down first |
| CoK or DKK only | 184 | Code moved down first, often merged |
| Nothing found | 53 | New code |

These are pairings by name and header comment. None has been compared with the
PoR routine, so 335 is an upper bound on what works unchanged.

**The main cost is not writing PoR code. It is moving 351 routines' worth of
code down to where PoR may use it**, without changing how CoK and DKK play.

## 2. Target structure

New projects, each with a matching test project:

| Project | Holds |
|---|---|
| `PoolOfRadiance.Core` | Module, character, class and race tables, spell and affect ids, game rules that differ |
| `PoolOfRadiance.Formats` | Character, item, affect and monster records, script address map and opcode table |
| `PoolOfRadiance.Presentation` | Captions, word tables, screen hosts, PoR-only screens (code wheel, ending) |
| `PoolOfRadiance.MonoGame` | DesktopGL library run by `ModernGoldBox.Desktop` |
| `PoolOfRadiance.Audio` | Sound data and driver choice. Create it only in phase 6 |

PoR's module builds directly on `ModernGoldBox.Core`. Do not create a Forgotten
Realms layer until a second Realms game shows what is shared.
`ProjectReferenceRulesTests` must reject any reference from a PoR project to a
Krynn, CoK or DKK project.

## 3. Rules for sharing

1. **Move code when a PoR slice needs it**, not before. No speculative
   generalising.
2. **Never copy a component into a PoR project.** If it cannot express PoR's
   difference, extend it where it is shared.
3. **Start from the DKK version** when CoK and DKK differ and DKK's is already
   the shared default. Check the recorded decisions first
   (`docs/dev/decisions.md`, and the comparisons in `docs/archived/dkk/compare/`).
4. **Compare all three Pascal sources before merging.**
   `tools/pascal_routine_compare.py` knows only CoK and DKK; add PoR in phase 0,
   and treat its result as a reading guide.
5. **Data before code.** Class limits, THAC0, saving throws, thief skills,
   experience, money kinds, spell and affect ids, border tiles and opcode
   numbers belong in per-game tables read by one rule.
6. **Keep CoK and DKK unchanged.** An extraction is a commit of its own, with no
   PoR behavior in it, and all existing tests pass before and after. Tests move
   with their code.
7. A difference in what the player sees needs the user's decision before a
   shared behavior changes.

## 4. Extractions, in order of value

The row counts are tracker rows that cite the code. A row can cite several, so
do not add them.

| # | Extraction | Now in | Rows | Needed by |
|---|---|---|---:|---|
| E1 | **One script machine.** Control flow, operands, arithmetic, compare, tables and dispatch in a shared machine; game commands and address maps supplied by each game. Opcode numbers stay per game (`EclOpcodeLayout`) | DKK `ScriptMachine`, CoK `EclVirtualMachine` | 54 and 31 | Phase 3 |
| E2 | **Spells and effects.** Caster, effect engine and effect handlers to `ModernGoldBox.Core`; moons, robes, deities and Krynn spells stay above as overrides | `Krynn.Core.Combat` | 57 (`SpellCaster`), about 70 (effects) | Phases 4 and 5 |
| E3 | **Money as a table of kinds.** Names, values and weights per game. CoK already handles seven kinds. The rules are shared (2026-12-27); PoR's coin values are still to come | CoK and DKK `MoneyRules`, `ModernGoldBox.Core.Treasure` | 14 | Phases 2 and 3 |
| E4 | **Exploration.** Party movement, doors and search, area map, script menus | `ExplorationSession`, `PartyMovement`, `AutomapWindow`, `Krynn.Presentation` | about 17 | Phases 1 and 3 |
| E5 | **Character values.** One stat and equipment recalculation, hit points, thief skills, scroll rules | CoK and DKK character services, `Krynn.Core.Characters` | about 20 | Phase 2 |
| E6 | **Graphics decoding and frames.** Sprite, wall-set and picture-bit codecs to `ModernGoldBox.Formats`; one frame drawer with per-game tile tables | CoK and DKK formats and frames | about 16 | Phase 1 |
| E7 | **Town and aftermath.** Temple services, after-combat settlement and experience, camp spell storage | DKK and CoK, `Krynn.Core` | about 15 | Phases 3 and 4 |

E1 is the largest design risk. CoK and DKK built two different interpreters, and
some opcodes mean different things in each game. Recommended: start from
`ScriptMachine`, put it in a new `ModernGoldBox.Scripting` project, move DKK
onto it, then PoR. Move CoK only after PoR runs, so that one unfinished move does
not block the other two games.

E2 needs a seam in the shared engine for what a game adds to a spell or effect
(today `IGoldBoxEffectSubject` and `IGoldBoxFightHost`, with the Krynn additions above them). Design that seam from PoR's
`ovl12`, `ovl22` and `ovl24` before moving any file.

Code already in DKK's combat glue (round state, creature wrapper, battle setup,
missile flight) has no tracker row of its own where the lower layer is cited. A
PoR version would be a third copy, so generalise it in phase 4.

## 5. Phases

Each phase ends with something that runs in the window.

### Phase 0: foundations

- Settle the data release. In `original content/POOLRAD/GAME/POOLRAD/`,
  `GAME.OVR` has the size but not the SHA-256 that `re/inputs.toml` pins. Find
  the differing bytes and overlays, and record whether it is a patch or another
  release. Also check the other files against the manifest; keep the game data
  read-only.
- Read every PoR archive with the existing codecs: DAX (113 files), GEO, ECL,
  pictures, wall sets, `ITEMS`. Write down each codec that fails and why. This
  result can reorder E4 and E6.
- Disassemble every ECL block with a PoR `EclOpcodeLayout` (opcodes 0 to 61).
- Create the Core and Formats projects, `PoolOfRadianceModule`, `--game por` and
  the startup-screen entry.
- Let `tools/por_routine_tracker.py` accept **Implemented** and **Verified**,
  with a test column. It accepts neither today.
- Add PoR to the project goal and project list in `CLAUDE.md`.

**Done when:** every archive is read or its gap is listed, and every script
disassembles.

### Phase 1: walk around Phlan

Title and credits, a GEO map, walls, the 3D view, the area view, doors, the
clock. Use a fixed synthetic party. Triggers E6 and the first part of E4.

**Done when:** the party can walk New Phlan. Changing areas is not required
(user, 2026-12-27): apart from loading a save, the original loads a new map only
from a script command, so it comes with the script machine in phase 3.

### Phase 2: characters and party

Records and tables, creation, modification, the sheet, items, training, camp,
rest, saves in the port's own format. Uses the shared screens. Triggers E3 and
E5.

**Done when:** a party can be created, equipped, saved and loaded.

### Phase 3: scripts and town

Script events, text and menus, journal references, shops, temple, training hall.
Triggers E1, then E4 and E7.

**Done when:** New Phlan plays as in the original, without fights.

### Phase 4: combat without magic

Battle setup, movement, attacks, missiles, computer turns, loot and experience.
Most of `ovl08`, `ovl10` and `ovl31` already points at shared code.

**Done when:** the first fights of the slums can be won and lost.

### Phase 5: magic and monster abilities

Spells of levels 1 to 3, scrolls, items, affects, and the abilities with no C#
(blood drain, rake, gaseous form, troll revival, mummy rot, acid spit, thrown
oil). Triggers E2. Record player-facing spell behavior in a PoR `spells.md`.

**Done when:** every spell and affect has tests from the PoR source.

### Phase 6: the rest of the game

Wilderness travel and its combat bridge, training manuals and restricted items,
Animate Dead, the three script commands with no handler (29, 56, 60), the ending,
sound (through `ModernGoldBox.Emulation`), the code wheel.

**Done when:** the game can be finished.

### Phase 7: acceptance

The user plays it. A shared screen already accepted in another game gets a short
smoke checklist; PoR's overrides and data get a full check.

## 6. Keeping the record

- Compare each PoR routine when its phase reaches it, and set its status from the
  Pascal, not from a C# name.
- Use the `PORT DEFECT`, `SOURCE DEFECT` and `DECIDED` comments, citing the PoR
  file and lines. The decompilation also marks `QUIRK`; check each one as a
  possible source defect.
- Run `python3 tools/por_routine_tracker.py` after each slice.
- Start `docs/dev/PoR/remaining-work.md` with phase 0.

## 7. Decisions needed

Each has a proposed default. D1 to D3 and D6 are decided (see [decisions](../decisions.md)); D4 waits for the end of the port;
D5 is open.

| # | Question | Proposed default | Needed by |
|---|---|---|---|
| D1 | Modern features from CoK and DKK (mouse, message pacing, area map showing explored squares, Fix, cast spells stay chosen) | **Mouse, message pacing and explored-squares area map: yes** (user, 2026-12-29). Fix is in. Cast spells stay memorized | Phases 1 to 3 |
| D2 | A new `ModernGoldBox.Scripting` project for the shared script machine | **Yes** (user, 2026-12-28) | Phase 3 |
| D3 | Move CoK to the shared script machine | **After PoR runs** (user, 2026-12-29) | Phase 3 |
| D4 | Code wheel | Leave it out. **Decide at the end of the port** (user, 2026-12-29) | Phase 6 |
| D5 | Where PoR differs from a shared rule that looks like an improvement (for example AI target choice or area spells) | Ask case by case, newer behavior proposed | Phases 4 and 5 |
| D6 | Loading original PoR saves, or moving a party to a later game | **Neither** (user, 2026-12-29) | Phase 2 |
