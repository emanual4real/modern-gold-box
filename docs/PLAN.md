# Project plan

Current direction, milestones and the order of work for Modern Gold Box. Goals,
override rules, repository boundaries, comment conventions and testing rules are
in [CLAUDE.md](../CLAUDE.md), which takes precedence.

*Champions of Krynn* (CoK) has its own guide,
[krynn/cok/PORTING_README.md](./krynn/cok/PORTING_README.md): the porting
workflow, its baseline, Milestone 1 and its checkpoints. The workflow steps
there for reading Pascal, building format readers and porting rules still apply
to any game; its order of work was for CoK and does not apply to *Death Knights
of Krynn* (DKK).

**Status of this plan (2026-12-21):** the milestones, recorded decisions,
approach and phase order are the user's or approved by the user. The open
questions below are not decided.

## Where the project stands

| Milestone | State |
|---|---|
| 1. CoK accepted by playthrough | Paused on 2026-12-21. Not complete; user acceptance is very far along. Open items are in [krynn/cok/pending/](./krynn/cok/pending/) |
| 2. DKK, and a path for further games | In progress; no DKK code yet |

The code is mostly CoK's. The `ChampionsOfKrynn.*` projects hold about 97,000
lines of C#; the shared `ModernGoldBox.*` libraries hold about 6,000, much of it
sound emulation. The application shell is `ChampionsOfKrynn.MonoGame`. Adding
DKK is therefore as much about separating what is shared as about porting what
is new.

## Milestone 2: done when

- [ ] DKK is playable in the same application and accepted by the user's
      playthrough.
- [ ] DKK imports CoK characters from the port's JSON files.
- [ ] CoK still works as it did when paused.
- [ ] Adding another game is easy: its rules, formats, data and screens go in
      its own projects, and shared code changes only for features that no
      earlier game has.

## Decisions

| Date | Decision |
|---|---|
| 2026-12-20 | DKK can import CoK characters |
| 2026-12-21 | The import reads the port's JSON files only, not original DOS files |
| 2026-12-21 | Milestone 1 is paused and Milestone 2 started |
| 2026-12-21 | The approach and phase order below are approved, including an early playable slice |

Where DKK differs from CoK, DKK's behavior is the proposed default and the user
decides. Record each answer in the Decisions list of the matching
[comparison](./krynn/dkk/README.md).

## Approach

1. **Compare, then share.** Before writing DKK code for a system, compare the
   two Pascal sources. A matching name or constant proves nothing.
   - Same behavior: move the CoK code into a `ModernGoldBox.*` project, and have
     both games use it.
   - Same shape, different data or rules: share the mechanism and give each game
     its own tables or policy.
   - Different: write it in `DeathKnightsOfKrynn.*`.
2. **Move only what DKK needs now.** Do not reorganize CoK ahead of a slice.
3. **Keep CoK working.** A move into a shared project changes no CoK behavior,
   and the CoK tests pass afterwards.
4. **Work in vertical slices.** Get DKK running thinly from start to map as soon
   as possible, then deepen it, so that the user can play-test early.

## Phases

### 0. Baseline

- [ ] Record the DKK release, source revision and build (the
      [comparison](./krynn/dkk/cok-dkk-comparison.md) pins DOS v1.1).
- [ ] Try to rebuild the original with the reference toolchain.
- [ ] Add a DKK routine mapping and tracker.
      `tools/pascal_source_inventory.py` handles only CoK.
- [ ] Check that the shared DAX reader reads DKK's archives.

### 1. Characters and import

- [ ] Compare the character records and DKK's `LoadChar` conversion line by
      line.
- [ ] Create `DeathKnightsOfKrynn.Core`, `.Formats` and their tests.
- [ ] Define DKK's character and its JSON form.
- [ ] Import CoK characters from character files and party save slots, showing
      what the conversion changes or drops.

### 2. One application, two games

- [ ] Decide how the player picks a game and what the shell is called.
- [ ] Separate the game-independent parts of `ChampionsOfKrynn.MonoGame` and
      `.Presentation` that the next phase needs.

### 3. First playable slice

- [ ] Start DKK, load a party, show the first map, move, run one script, save
      and load.

### 4. Scripts and exploration

- [ ] DKK's script commands. Some opcodes mean something else than in CoK, so
      DKK never falls back to CoK's table.
- [ ] World memory, maps, overland movement and time.

### 5. Camp, magic, items and services

- [ ] Creation, training and progression (DKK goes to higher levels).
- [ ] Spells, effects, camp, items, money, shop, temple and the vault.

### 6. Combat

- [ ] Setup, actions, AI, movement, post-combat.

### 7. Start-up, sound and music

- [ ] Title and intro, sound effects, and DKK's music driver.

### 8. Acceptance

- [ ] The user plays DKK through.

## Open questions

- How does one shell host both games (phase 2)?
- Do the CoK decisions of 2026-12-20 (mouse support, attract demo, message
  pacing, window icon, fixed year wrap) and the CoK user overrides apply to DKK
  and to shared code?
- Where does code go that both Krynn games share but other Gold Box games would
  not?
- No source is available here for most later games, so how to port them, and in
  what order after DKK, is not decided.

## Status values

Use the same values in every status document and in the routine trackers:

| Status | Requirement |
|---|---|
| Not started | No C# owner. |
| Partial | Some of the behavior is ported. The missing or stubbed part is named. |
| Implemented | The full behavior is ported and covered by tests whose expectations are derived from the cited Pascal lines. |
| Verified | Implemented, and compared with a reproducible reference observation or accepted by the user. |
| Intentionally deferred / Not applicable | The reason is recorded. |

Scaffolding, a matching name, and tests that only restate the C# do not justify
**Implemented**.
