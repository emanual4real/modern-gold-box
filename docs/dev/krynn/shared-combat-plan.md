# Shared combat plan (CoK and DKK)

> 2026-12-26: CoK's camp spells now run on the shared spell caster (`CampCastCommand`, `ChampionsCampCaster`). `CampSpellHandlerDispatcher`, `AbilityEffectSpellService`, `NoncombatRemovalLayer` and `CombatEffectApplicationConditionService` are gone; text below naming them is history.

Status: proposed 2026-12-24; decisions 1, 2, 3, 5, 6 and 7 answered, 4 open per feature (section 6). This is the "Shared screens"
slice 4. No code moves until the comparisons are written and answered in one batch (decision 6).

Rule for the whole plan (CLAUDE.md): where DKK differs from CoK, **DKK's behavior is the proposed default**; the
user decides each difference before CoK changes. Same behavior is moved down once; same shape with different data or rules
shares the mechanism and takes a per-game table or policy.

## 1. Where the two games stand

| | CoK | DKK |
|---|---|---|
| Core | `ChampionsOfKrynn.Core/Combat`, 145 files, about 23.6k lines. Built as `CombatSession` over `CombatantState` wrapping the CoK `Character`, with an event stream, a headless AI/encounter coordinator and many extra `PORT DEFECT` seams | `DeathKnightsOfKrynn.Core/Combat`, 45 files plus `Effects/`, about 12.5k lines. Built as source-shaped `CombatLoop` over `RoundCreature` and `ICombatLoopServices` |
| Presentation | `ChampionsOfKrynn.Presentation/Combat` (33 files) and the MonoGame combat screens, in the text grid and the old sessions | `CombatView`, `CombatControl`, `CombatCuePlayer` on `IndexedCanvas` |
| Completeness | Most rules, spells, AI, post-combat and animation are ported; some marked Partial in `archived/cok/pending/combat.md` | Loop, order, round start, AI, targeting, effects engine, spells and arena exist; manual turn, some messages, timing and `DetermineCombatResults` not accepted (`archived/dkk/pending/combat.md`) |
| Already shared | `Krynn.Core.Combat` holds only `CombatFacing` and `CombatGeometry`; saving throws, treasure and spells are in `Krynn.Core` | same |

Pascal units involved (lines CoK / DKK): `combat` 614/599, `cbtacts` 1988/2248, `combatai` 899/724, `cbtmap` 630/713,
`combatst` 878/867, `postcbt` 703/577, `effhndlr` 2238/1958, `fxengine` 1146/1184, `magic` 2747/2955 (combat part),
`pathing` 316/313, `charhlp` 1813/1879 (combat helpers).

Comparisons already written in `docs/dev/krynn/dkk/compare/`: `combatst`, `cbtmap`, `combat-flow` (the `$24` command), `postcbt`,
`fxengine`, `charhlp`, `pathing`, `combatst`. Missing: `combat.pas`, `cbtacts.pas`, `combatai.pas`, `effhndlr.pas`, the
combat spells of `magic.pas`, and the combat display routines. Decisions already made there carry over (for example CS-4,
CS-5, CS-7).

The main structural fact: the two cores have **different shapes**. DKK's follows the source (loop plus services); CoK's is a
larger session-and-events design. Sharing means choosing one shape for the shared code. The default is DKK's.

## 2. Target architecture

Same pattern as camp: small interfaces and a policy, no shared code naming a game's character type.

| Layer | Holds |
|---|---|
| `ModernGoldBox.Core.Combat` | What has no Krynn assumption: arena grid and terrain probe, pathing and line walking, `CombatLoop`, round order, round start, target lists, attack resolution, effect engine mechanics, `ICombatant` and the small combatant interfaces (position, attacks, movement, effects), `ICombatPolicy` |
| `Krynn.Core.Combat` | Krynn rules: turn undead, Knight and Paladin abilities, moon-dependent spells, Krynn spell and effect handlers, post-combat rules the two Krynn games share |
| `<Game>.Core.Combat` | Tables and overrides only: terrain tables, THAC0 and rate tables, spell lists, differing arena builders, `DetermineCombatResults` differences (NPC treasure share, bank pool) |
| `ModernGoldBox.Presentation` | Combat view, menus, creature panel, message window, cue player, missile and downed animations, over `ICombatPresentation` |
| `<Game>.Presentation` | Captions, sprite resolvers, per-game policy |

`NoKrynnConceptsTests` and `ProjectReferenceRulesTests` must keep passing; characters stay mutable classes
(`ICharacterPart<T>`). Combat reaches a character only through small interfaces its character type implements
(extending `ISavingThrower`, `IMoneyHolder`, `ICasterLevelSubject`), never by naming the type. DKK's immutable
`DeathKnightsCharacter` records finish moving to mutable parts first ([decisions](../decisions.md)), because the shared loop changes characters in
place.

## 3. Method for every slice

1. Compare both Pascal units with `tools/pascal_routine_compare.py`; write `dkk/compare/<unit>.md` with a Decisions table
   (IDs `CB-n`, DKK as the proposed default). Check existing comparisons first.
2. The user answers the decisions. Nothing is shared past an unanswered difference.
3. Move the DKK code, or the CoK code where the rule is identical and CoK's version is more complete, into the shared
   project behind the interfaces. Keep the source quirks and tag `SOURCE DEFECT`/`PORT DEFECT`/`DECIDED` per CLAUDE.md.
4. Move CoK onto it: delete CoK's duplicate, add the per-game policy for each decided difference, keep CoK's tests green or
   re-base them on the Pascal.
5. Tests: shared behavior once, in `ModernGoldBox.Core.Tests` / `Krynn.Core.Tests` against a synthetic combatant; per game, one
   test per policy difference plus one composition test.
6. Run `tools/pascal_source_inventory.py`, update the mapping CSV and the status docs.

## 4. Slices, bottom up

Each slice is finished (both games green) before the next starts.

| # | Slice | Pascal | Notes |
|---|---|---|---|
| C0 | Combatant interfaces, `ICombatPolicy`, synthetic test combatant; finish DKK's mutable character parts | `types`, `charhlp` | Prerequisite. Also decide the shared home of `RoundCreature` and `CombatantState` fields |
| C1 | Geometry, pathing, line walking, terrain probe | `pathing`, `cbtmap` | Decided: grid, footprint, view and probe rules shared; clouds and bodies drawn over the ground (CM-1, CM-3, CM-5, DKK); the probe knows acid pools and cloudkill (CM-4); exploded creatures redrawn where a game has them (CM-2); terrain tables, cursor and skull art per game (CM-7, CM-8, P-1); a downed creature keeps its queued spell as in DKK (CM-6) |
| C2 | Arena build and placement | `combatst` | Decided: each game keeps its wilderness generator and dungeon corner tiles (CS-1 to CS-3, CS-7, CS-8); DKK's placement for both, CoK with no direction flags so its monsters stay in one direction, demo distance per game (CS-4, 2026-12-25); DKK's duel rule for both, all duel code marked for possible removal (CS-5, 2026-12-25; the duel flag is never set in either game); quick-fight magic stays between fights, with Alt-M working in both games (CS-6, see the requirement below) |
| C3 | Round start, order, attack rates, movement | `cbtacts` start, `combat` | Decided: `RecalcMovement`, haste first, no 1-96 limit (a safe cap in C#), boots, stored movement (CH-1 to CH-4); sweep budget = attack level (CH-5, CH-D2); Knight and Ranger caster levels at full level and the Paladin level counted (CH-6, CH-7, CH-D4) |
| C4 | Attacks, damage, ranged, flee, turn undead, guard | `cbtacts` | Decided in `cbtacts.md` CB-1 to CB-14 (DKK rules, with CoK's computer item use and `FindCureTarget`, CB-8a and CB-8f); weapon reach from the item table (CB-11); effect 51 counts as helpless in both (CH-11); ally target lists (CH-12) |
| C5 | Effects engine and handlers, conditions 0 to 24 | `fxengine`, `effhndlr` | Decided in `effhndlr.md` EH-1 to EH-9 (DKK rules, except that disruption weapons stay per game, EH-4; acid pools CoK content and cloudkill DKK content; clouds are DKK's records with CoK's "Creates a noxious cloud" line kept, MG-5); per-game effect lists on the unified ids |
| C6 | Combat spells and area shapes | `magic` | Decided in `magic.md` MG-1 to MG-14: the 13 spells CoK leaves empty get DKK's code in both games (MG-1; Feeblemind applies Feeblemind, MG-9; Restoration does nothing for CoK until a level drain exists, MG-13); DKK rules for Fear, class casting, clouds, Charm Monsters and one-side area spells (Bless drops adjacent targets, Curse does not, MG-8); Charm Person keeps both games' rules (MG-2); DKK lightning, scatter animations and spell lists (MG-10 to MG-12); one shared breath table (MG-14). Update `docs/user/krynn/spells.md` for every spell whose behavior changes |
| C7 | AI | `combatai` | CoK 899 vs DKK 724 lines; item selection is a known SOURCE DEFECT in both; morale and approach pattern compared |
| C8 | Post-combat | `postcbt` | Decided in `postcbt.md`: treasure line, no menu when nothing is left, level-up flag (PC-3, PC-4, PC-7); CoK's disarm return, bank text and NPC share per game (PC-1, PC-2, PC-5); the claim-treasure question starts on Yes in both games (PC-6); the cleared-effect list is DKK's plus CoK's two extras (PC-8) |
| C9 | The `$24` command and script integration | `eclvm` | DKK's vault and CoK's overlay differences stay per game |
| C9a | CoK onto the shared loop | `combat` | CoK runs its turns through DKK's `CombatLoop` over `RoundCreature` and a services interface, with the optional event sink (decision 2), and `CombatSession` is retired. Every CoK-only behavior is listed and either kept as shared code or put to the user (section 5); tests are rewritten from the Pascal (decision 7). Must be done before C10 |
| C10 | Combat presentation | `combat` display, `cbtmap` draw | `CombatView`, creature panel, menus, cues, missile and downed animations move to `ModernGoldBox.Presentation`; CoK's text-grid combat screens are replaced, and its animations are kept as shared features |
| C11 | Acceptance | | By eye, per "Status values" in CLAUDE.md: DKK first, then CoK, one combat each of melee, ranged, spell, flee, turn undead and defeat |

Order notes after the decisions (2026-12-24):

- C1 and C2 can start at once; they have no open question left.
- Alt-M for DKK was built in C7 (2026-12-25).
- C6 grows: the MG-1 spells in CoK need new tests written from DKK's Pascal, new spell guide entries, and a check that CoK's existing combat profiles and the camp casts still agree.
- C8 must not drop CoK's NPC share, disarm return or bank text, since they are per-game decisions.
- Open code questions, none of them comparisons: the shared home of `RoundCreature` and `CombatantState` (C0), and the generic parts that go in `ModernGoldBox.Core`.

## 5. Risks

- CoK's combat is about twice DKK's size, with many headless seams and an event stream that DKK lacks. Moving CoK onto the
  DKK shape can lose features the player has. Every CoK-only behavior is listed during its slice and either kept as shared
  code or put to the user as an override; nothing is dropped silently.
- CoK's 145-file test suite is written against `CombatSession`. Tests move with the code, and where the shape changes they are
  re-based on the Pascal source, never loosened to pass (CLAUDE.md).
- DKK combat is not accepted yet and the user deferred its tuning. Sharing from it means finishing it as shared code, so slices
  C3 to C10 also close DKK's open items in `archived/dkk/pending/combat.md`.
- Seeds: the dice and order must stay identical to the source so both games can be checked against recorded fights.

## 6. Decisions

Answered by the user on 2026-12-24:

| # | Question | Answer |
|---|---|---|
| 1 | Sequence | DKK combat is not finished, so **share slice by slice** while finishing it |
| 2 | Shared shape | **DKK's `CombatLoop`** over `RoundCreature` and a services interface (with the optional event sink recommended below) |
| 3 | Layer | **Generic combat in `ModernGoldBox.Core`**, Krynn rules in `Krynn.Core` |
| 4 | CoK-only features | Open per item. The DKK rule book says **sweep attacks are implemented** (in DKK), so sweeps are reviewed in slice C4 against both sources, not assumed to be a CoK-only feature |
| 5 | Presentation | **DKK's screens, option (a)**, item by item: 5.1 arena = DKK `CombatView`; 5.2 missile flight = DKK; 5.3 effect messages and flashes = DKK `CombatCuePlayer`, its PORT DEFECT (messages shown after the turn) to be reviewed later; 5.4 downed creature = DKK's, to be updated afterwards (the fall animation); 5.5 player's turn and creature info = DKK `CombatControl` |
| 6 | Difference decisions | **All comparisons first**, then the user answers in one batch. Order: `combat`, `cbtacts`, `combatai`, `effhndlr`, combat part of `magic`, then update the existing ones. No code moves before the batch is answered |
| 7 | Tests | **Rewrite** each slice's tests fresh from the Pascal source; CoK's combat tests are deleted as their code moves |

### Decision 2 recommendation: DKK's loop and services, plus an optional event sink

Use DKK's `CombatLoop` over `RoundCreature` and a services interface as the shared mechanism. Reasons: it follows the source
routine by routine, so the quirks the source has (slot limits, `finished` staying set, initiative below -1) are kept by
construction; it is the DKK-first default; and the services interface is the seam where each game plugs its screens and
tables. CoK's event stream is what its screens and tests use today. Since decision 7 rewrites the tests, nothing needs the
stream, but the screens do need an ordered record of what happened in a turn (attack lines, spell messages, downed creatures).
So the shared loop gets a small optional event sink that the services fill, and the shared screens read it. CoK's
`CombatSession` is then retired slice by slice. The cost is that CoK's session-based code is rewritten rather than reused; the
benefit is one source-shaped implementation instead of two.

### Decision 5 detail: what each presentation is today

| | CoK | DKK |
|---|---|---|
| Arena view | `MonoGameCombat` (+ sprite resources), text grid and its own viewport, `CombatViewportState` | `CombatView` (575 lines): combat frame, 7 by 7 cells of 24 by 24 tiles on `IndexedCanvas`, `ScrollView`, the terrain drawn under clouds and bodies (`DrawTerrainCell`) |
| Missile flight | `CombatMissileFlight`, `CombatMissilePresentation` | `CombatView.BeginFlight/AdvanceFlight` (`CombatAnimateMovingIcon`), view centred between the ends |
| Effect flashes and messages | `CombatMessagePanel`, `CombatPresentationCueService` | `CombatCuePlayer` (`PrintCreatureMessage`, `PrintNameStringAnim`); PORT DEFECT: shown after the turn, not as each effect happens |
| Downed creature | `CombatDownedAnimation` (skull step, then corpse) | `CombatView.Dying`: the icon stays until the fall is drawn; the fall animation is not done (gap in `compare/combat-flow.md`) |
| Player's turn | `CombatScreenSession` modes | `CombatControl` (1132 lines): the combat menu, aim, creature info, over `HorizontalMenuView` |
| Creature info | `CombatCreatureInfoPanel`, `CombatCreatureInfoLayout` | `CombatControl` (`CombatPrintCreatureInfo`) |

Option (a): DKK's view and control become the shared screens in `ModernGoldBox.Presentation`, over an
`ICombatPresentation`-style interface and the game's tile and sprite source; CoK's animations that DKK lacks (the downed
skull and corpse steps, moving-icon facing frames) are compared against the source and added to the shared view, then CoK's
MonoGame combat is replaced. One screen is accepted once for both games, as the camp slice did. Cost: CoK's combat look
changes to DKK's layout (the user already accepted this for menus, camp and the character sheet), and the shared view needs
the Krynn-neutral tile and sprite provider interface.

Option (b): keep both screens and share only rules. Cheaper now, but every screen fix and acceptance is done twice, which is
what the shared-screens decision of 2026-12-24 was meant to end.

Recommendation: (a).

Still open for the user: decision 4, per feature as the comparisons find them. CoK-only animations are compared with the source later and added to the shared view only if the user asks.

Known decisions that already apply: CS-4 and CS-5 (DKK, 2026-12-22), CS-7 (each game keeps its tile), the DKK-first class
alignment and menu decisions, and the shared screens rule of 2026-12-24.

## Requirement from CS-6 (2026-12-24): quick-fight magic and Alt-M

The quick-fight magic setting (`magicEnabled` in CoK, `magicOn` in DKK) stays as the player set it from one fight to the next (DKK rule; CoK cleared it at the start of each fight, `combatst.pas:832`). Alt-M (scan code 50) toggles it, shows "Magic On" or "Magic Off", and must work on a manual turn (`combat.pas` CoK 282-286, DKK 346-350) and during a computer turn (`combatai.pas` CoK 619-626, DKK 510-514).

Since 2026-12-25 the setting lives above the fight in both games (`QuickFightMagic`), so it stays between fights, and Alt-M works in DKK (`CombatControl.ToggleMagic`).

State when written:
- CoK: Alt-M is wired in both places (`MonoGameCombat.cs:462` manual, `ComputerTurnKey` computer). The flag is per `CombatScreenSession`, so it starts off every fight; it needs to live above the fight.
- DKK: built 2026-12-25 (C7). Alt-M works on a manual turn and during a computer turn (also plain `2` there, the source defect), and shows "magic on" or "magic off".
- Both: the source also toggles on a plain '2' key (`combatai.pas:615-622`, a source defect recorded in `CombatAiKey.cs`). That stays as decided unless you say otherwise.

## C0 decisions (user, 2026-12-24)

- **Q1: one shared creature class** in `ModernGoldBox.Core.Combat`, under DKK's field names (`Panicked`, `AttacksTaken`, and so on), reaching a character only through small interfaces such as `ICombatCharacter`. CoK's extra fields move in where the feature is shared; the rest sit in a per-game extension object. DKK moves onto it first (it is the default shape), then CoK.
- **Q2: layer split.** Turn undead, Paladin turning (CB-2, CB-4, CB-14) and aging deaths (CB-10) are features of other Gold Box games, so they go in `ModernGoldBox.Core.Combat`, with the tables (turn undead columns, race age limits) supplied by each game through `ICombatPolicy`. Knight leadership (CB-9), the moon-dependent spells and the Krynn spell and effect handlers stay in `Krynn.Core.Combat`, because the Knight class and the moons are Krynn concepts (CLAUDE.md).
- Evidence for the other-games claim, not yet read in full: `poolrad-decomp/c/game/ovl08.c` (combat turns) and `dark-queen-of-krynn/src/c/combat.c`, `aiturn.c`, `cbaction.c` mention turning; `dark-queen-of-krynn/src/c/combat.c`, `cbtutil.c` and `poolrad-decomp/c/game/ovl28.c` mention aging. Before moving each rule, compare those sources with the two Pascal ones (CLAUDE.md "Multiple games and overrides"); where a game differs, the policy carries the difference.

## C0 progress

Done 2026-12-24 (step 1, DKK onto the shared creature): `ModernGoldBox.Core.Combat` holds `CombatSide` (Player 0, Enemy 1, as both Pascal sources number them), `ICombatCharacter` (name, side, in play, hit points) and `CombatCreature`, the per-fight state under DKK's field names. DKK's `RoundCreature` now derives from `CombatCreature` and adds only its typed `Character` and `Target`; `DeathKnightsCharacter` implements `ICombatCharacter`. The shared class is named `CombatCreature` because DKK already has a `Combatant` record (the arena slot). Tests: `CombatCreatureTests` (5). The full build and the DKK Core, Formats and Presentation, Krynn Core, ModernGoldBox Core and Desktop tests pass.

Found: CoK's own `CombatSide` numbers the sides the other way round (Enemy 0, Player 1) from both Pascal sources; the shared enum follows the Pascal, and CoK's values are translated when CoK moves on (`PORT DEFECT` note on the enum).

Next (step 2): CoK's `CombatantState` onto `CombatCreature`, with its extra fields (flank spread, overkill, undead level, weapon profile, silence flag) either moved in where DKK has the same feature or kept in a CoK extension; then `ICombatPolicy`.

Done 2026-12-24 (step 2a, CoK onto the shared creature): `CombatantState` now derives from `CombatCreature`. The side moved off the character and onto the creature (`CombatCreature.Side`, virtual; DKK's `RoundCreature` overrides it to read `Character.Combat.Side`, because both Pascal sources keep it in the character record, so `ICombatCharacter` no longer has a side). CoK's own `CombatSide` is gone: CoK uses the shared enum (Player 0, Enemy 1, as the Pascal; CoK's had them reversed, and no test or code depended on the numbers). `Character` implements `ICombatCharacter`. Fields renamed to DKK's names, matched one for one against both `TCombatRec` records: `ItemUseAllowed` is `CanUseItem`, `AttackPhase` is `AttackForm`, `SweepBudget` is `SweepTargets`, `MadeAttack` is `Attacked`, `Overkill` is `DyingTurns`, `FlankCount` is `AttacksTaken`, `Turned` is `Panicked`, `TurnUses` is `TurnAttempts`, `FlankSpread` is `AttackAngles`, `ArtificialIntelligenceStance` is `AiStance`; `CanCast`, `Movement`, `Guarding` and `Fleeing` already matched and now come from the base. 236 uses were renamed by the compiler's errors. Every test project passes (CoK Core 3,240, Formats 635, Presentation 1,183; DKK Core 21, Formats 1,732, Presentation 189; Krynn Core 132; ModernGoldBox Core 117; Desktop 7).

Still on CoK's own representation, not yet shared (step 2b): `Initiative` (int; shared is a signed byte), `QueuedSpell` and its source (a `SpellId`; shared is the spell id byte), `Facing` (`CombatFacing`; shared is `GridDirection`), `Target` (a `CharacterId`; shared is the creature itself), `Position` (a `CombatPosition`; shared is X and Y), and the CoK-only fields: half attack rates, weapon profile, silence flag, `UndeadLevel`, armor class calculations, event sink and `InitiativeModifier`. `SetSide` now also writes through the shared setter, which is public.

Done 2026-12-24 (step 2b): the rest of CoK's per-fight state shares the base storage.

- **Facing**: `Krynn.Core.Combat.CombatFacing` is gone; CoK, `CombatGeometry` (in `ModernGoldBox.Core.Combat` since C4b) and their tests use `ModernGoldBox.Core.GridDirection` (the same eight values, c_dir.pas). CoK's `Facing` is the base property.
- **Position**: `CombatantState.Position` is now read and written through the base `X` and `Y`.
- **Queued spell**: `QueuedSpell` (a `SpellId`) reads and writes the base `SpellCast` byte as the shared spell number; `QueuedSpellSource` stays CoK's.
- **Initiative**: the base signed byte, as both Pascal sources (ShortInt). Two CoK writes gained a cast; their values are already bounded (0 to 20, and 1 or more). The test `BlinkVetoesTargetingOnlyWhenTargetHasNoInitiative` set 256 to check the `Byte()` wrap in `EffBlinking` (`effhndlr.pas:1116-1121`); a ShortInt cannot hold 256, so it now sets -1, which reads as 255 and does not veto (expectation changed after re-reading the Pascal).
- **Target**: the base holds the creature itself, as both sources' `target: Pointer`. CoK reads its id through `TargetId`; 9 writes pass the creature instead of its id, and tests that named an id no creature had use `CombatSessionTestCreatures.Absent(id)`.

CoK-only fields stay on `CombatantState`, which acts as CoK's extension of the shared creature: `IsPartyMember`, `InitiativeModifier`, the half attack rates and weapon profile, `SilenceBlocked`, `UndeadLevel`, the armor class calculations, `StatsRecalculation` and the event sink. Next: `ICombatPolicy`, then C1.

Done 2026-12-25 (step 3, `ICombatPolicy`; C0 complete): `ModernGoldBox.Core.Combat.ICombatPolicy` gives the shared rules each game's terrain table and its special terrain numbers (`CombatSpecialTerrains`: stinking cloud, corpse, and acid pool or cloudkill where the game has one, decision CM-4). `CombatTerrain` (the four-byte terrain record, identical in both Pascal sources) moved from DKK into Core; CoK's `CombatTerrainDefinition` is replaced by it (its `TileId` is DKK's `Code`). `ChampionsCombatPolicy` (65 entries; acid pool 29, stinking cloud 30, corpse 31) and `DeathKnightsCombatPolicy` (69 entries; cloudkill 28, stinking cloud 29, corpse 31) are registered by `ChampionsGameModule` and `DeathKnightsGameModule`. There is no Core default: no terrain table fits every game. Tests: `ChampionsCombatPolicyTests` and `DeathKnightsCombatPolicyTests` (3 each). Turn undead columns and race age limits join the policy with the slices that move those rules. Next: C1 (geometry, pathing, terrain probe).

## C1 progress

Done 2026-12-25 (C1a, the terrain probe):
- `CombatTerrainProbe` and `ICombatCellReader` in `ModernGoldBox.Core.Combat` are shared; both games call them.
- CoK now follows CM-3, CM-4 and CM-6; see "Implemented" in `compare/cbtmap.md`.
- Tests: four CoK probe cases and three downed-creature assertions follow the decided rule. Six new Core tests cover the shared probe.
- Deferred: CM-5 moves to the cloud work, and CM-1, CM-2 and CM-7 to C10.

Done 2026-12-25 (C1b, pathing and the arena grid):
- Pathing: both games already used Core's `GridLineWalker`, `GridPathStepper`, `GridTargetListBuilder` and `GridDirectionPolicy` (`pathing.md`: the unit is the same in both). DKK's unused copy, `PathingRules`, is removed. `GridDirectionPolicy.IsToward` now answers False for a direction from 9 to 254 instead of throwing, as P-D1 decided for both games; its tests moved to `GridDirectionPolicyTests`.
- Arena: `ModernGoldBox.Core.Combat.CombatArenaGrid` holds the 50 by 25 cells (types.pas:TArena, the same in both) and reads them through the game's `ICombatPolicy`. DKK's `CombatArena` and CoK's `CombatArenaState` derive from it. CoK's acid pool, cloud and corpse numbers now come from its policy. No behavior changes: CoK still checks every cell it is given, and DKK still accepts blank arenas of terrain 0.
- Wilderness builders stay per game (CS-1 to CS-3). The dungeon builder was already shared.

C1 is complete apart from the parts deferred above (CM-5 to the cloud work; CM-1, CM-2 and CM-7 to C10). Next: C2.

## C2 progress

Done 2026-12-25 (C2 complete):
- Placement: `ModernGoldBox.Core.Combat.CombatPlacement` is shared and both games use it (CS-4, CS-5). Details are under "Shared placement" in `compare/combatst.md`.
- Ally morale on entering a fight: `CombatEntryRules.NpcOnEntry`, shared. CoK now applies it even when a fight has no arena map, which closes a `PORT DEFECT`.
- Quick-fight magic: `QuickFightMagic` lives above the fight in both games (CS-6), with Alt-M in both.
- Arena builders: the dungeon builder was already shared, and the wilderness builders stay per game (CS-1 to CS-3).
- Tests: the placement rules are tested once in `ModernGoldBox.Core.Tests`, with a few composition tests per game.
- Not checked by eye.

## C3 progress

Done 2026-12-25 (C3 complete):
- Shared in `ModernGoldBox.Core.Combat`: `CombatRoundStart` (BeginRound), `CombatOrder`, `AttackRateRules`, `CombatMovementRules` and `DexterityRules`. The sweep budget is `Krynn.Core.Combat.AttackLevelRules`. `ICombatCharacter` gained dexterity, the second attack rate and the attack level.
- Movement follows CH-1 to CH-4 in both games. CoK's stored value still holds armor and load only; `CharacterMovement.Current` adds haste, slowness and magic boots wherever it is read. The zone modifier is not in CoK's stored value (`PORT DEFECT`: DKK's stat recalculation includes it).
- CoK's sweep budget now counts the Paladin level (CH-5), and a Paladin of level 9 or more casts at that level in both games (CH-D4).
- Four CoK port defects closed; both Pascal sources agree on each:
  - dexterity now affects initiative (`cbtacts.pas:206-240`);
  - surprise bit 0 is the party and bit 1 the enemies; the port had them swapped (`cbtacts.pas:232`);
  - a half attack now counts in the second, fourth and later even rounds, not the first (`cbtacts.pas:594-606`);
  - guard, target and flank counts are no longer cleared at the round start (`combat.pas:197-199`).
- Decided (user, 2026-12-25): the CoK SURPRISE opcode (`eclvm.pas:877-912`) writes its result where nothing is stored, so no script surprises anyone in the original. The port applies it, and keeps doing so.
- CoK still runs its turns through `CombatSession`, not `CombatLoop` (decision 2). Moving it over is slice C9a.
- Not checked by eye.

Next: C4.

## C4 progress

C4 is done in two parts: C4a (the command rules) and C4b (the attack and damage core, `AttackResolver` and `CombatAttackCommand`).

Done 2026-12-25 (C4a):
- Turn undead (CB-2, CB-3, CB-4, CB-14): `Krynn.Core.Combat.TurnUndeadRules` and `TurnUndeadTable`, used by both games.
- Leadership (CB-9): `Krynn.Core.Combat.KnightLeadership`. CoK Knights have it now; CoK prints "X leads Y." on the bottom line until the shared screens come (C10).
- Helpless effects (CH-11): `ModernGoldBox.Core.Combat.HelplessRules`.
- CoK only: NPC allies stay loyal after an attack on an ally (CB-1), an entangled enemy gets no free attack (CB-6), and the aim menu reaches the weapon's full table range (CB-11). CB-7 needed no change: the dual-class term was already gone.
- CoK port defects closed; both Pascal sources agree on each:
  - held, sleeping and snake-charmed enemies no longer get free or guard attacks (`cbtacts.pas:380`, `464-471`);
  - free and guard attacks measure from every cell of a large creature (`charhlp.pas:1389-1390`);
  - a creature that no enemy can see always escapes (`cbtacts.pas:538`);
  - turning undead needs a line of sight and takes the nearest of equal levels (`cbtacts.pas:745-757`).

Moved to other slices: CB-5 (the command line) to C10 with the shared menus; CB-8, CB-12 and CB-13 to C7 and CB-10 to C8, whose Pascal units they belong to; CH-12 to C7, because only the spell targeting of CB-8d lists allies.

Decided (user, 2026-12-25): CoK's party members leave quick fight as each fight starts, as DKK's leadership does; the CoK source kept the setting.

Decided (user, 2026-12-25): undead of level 12 stay immune to turning in CoK only; DKK keeps its own table, which turns them from column 8. In the game data the only one is the Skeletal Dragon (`MON2CHA` 56, undead level 12), and one script loads it: `ECL2` script 67, four of them in the Test of Battle in Sir Dargaard's tomb. The next highest is the Skeletal Knight, level 9. CoK clerics stop at level 8, so DKK's table would turn the dragons on 19 or more, or 16 or more for a level 7 or 8 cleric of Majere.

Done 2026-12-25 (C4b):
- `ModernGoldBox.Core.Combat.AttackRules`: the attack roll, the swings of both attack forms, weapon damage, backstab and the range penalty, used by both games. Each game answers its own questions through `IAttackHost` (`AttackResolver` for DKK, `CombatAttackHost` for CoK). `AttackFacing` holds the attack direction and the turn to face, and `CombatGeometry` moved from `Krynn.Core` because it names nothing of Krynn.
- CoK's normal, sweep, ranged, free and guard attacks now go through one `MakeAttack`, as in the source.
- CoK port defects closed; both Pascal sources agree on each:
  - a zone's attack modifiers count, one for the party and one for the monsters (`fxengine.pas:573-582`);
  - an attacker that goes down during its attack loses the attacks left in that form and its actions end (`cbtacts.pas:853-856`);
  - after a guard attack the guarded creature stays the target (`cbtacts.pas:385-386`, `913`);
  - free and guard attacks slay helpless defenders, and every attack notices a defender that becomes helpless midway;
  - a guard attack on a creature that cannot be targeted, such as an invisible one, is made (it raised an error), and a free attack on one is skipped (`cbtacts.pas:499`);
  - distances for the sweep, backstab, range penalty, effect 7, Zap Attacker and missile avoidance run between the nearest cells of large creatures (`charhlp.pas:1421-1436`), and the range penalty applies to every attack;
  - a guard attack no longer gets a swing when none are left, and a sweep works with a weapon that rolls no dice.

Decided (user, 2026-12-25): weapon damage below 0 is 0 in both games, as DKK's port already did. Both sources keep the damage in a Byte (CoK `gdvars.pas:396`, DKK `gdvars.pas:415`), so a roll plus a penalty below 0 wrapped to about 250.

Not checked by eye. Next: C5.

## C5 progress

Split into C5a (the engine), C5b (the handlers that behave the same in both games) and C5c (CoK onto the shared engine, retiring its separate effect services).

Done 2026-12-25 (C5a):
- `ModernGoldBox.Core.Combat.EffectEngine<TCreature>`: triggers, auras, spell resistance, adding and removing effects, granting an item's effect, non-weapon damage, healing, killing and the effects that end at 0 hit points. A game gives it `EffectTables` (condition lists, aura ranges, texts), an `IEffectHost` and creatures that are `IEffectSubject`.
- `Krynn.Core.SavingThrows.EffectSavingThrows`: the saving throw with the condition 12 effects, the moons and Dancing (EH-8).
- `Effect` and `CreatureStatus` moved to `ModernGoldBox.Core.Characters`; neither names anything of Krynn.
- DKK's `EffectEngine` keeps only its lists (`DeathKnightsEffectTables`), its handlers, `RecalcAbility`, `ToggleItemEffect` and `YellTaunt`. CoK is not on the engine yet and plays as before.
- DKK port defects closed (`fxengine.pas:208-227`, `1004-1064`; `cbtmap.pas:536-592`):
  - a creature killed outright by a spell or effect (Slay Living, Disintegrate, poison, disruption, a draining death) now falls, sounds and pauses, and a party member leaves a body; it only vanished. Monsters never leave a body, and Disintegrate is no exception to either rule (`magic.pas:2118-2131`, `cbtmap.pas:573-582`, checked 2026-12-25);
  - a creature dropped by spell or effect damage says so once; a second "goes down" was printed under it.
- EH-10 (spell resistance) decided 2026-12-25: DKK's rule in both games. CoK's port already plays that way.
- Not checked by eye.

Done 2026-12-25 (C5b):
- `Krynn.Core.Combat.Effects.KrynnEffectEngine<TCreature>` holds the handlers that behave the same in both games, with EH-1 (Silence), EH-3 (coughing) and EH-5 (poison) as decided. They are in Krynn.Core because they read races, classes and flags. A game gives it `KrynnEffectTexts`, an `IKrynnEffectHost`, creatures that are `IKrynnEffectSubject`, and its own rule for the weapons effect 93 halves.
- DKK's engine derives from it and registers only the handlers CoK does not have or does differently: Disruption (EH-4).
- Constitution regeneration now says "is fully healed" or "is partially healed" in DKK (`charhlp.pas:1353-1363`); it said nothing.
- CoK is not on the engine yet and plays as before.
- EH-11 (DKK in both games) and EH-12 (Immolate: fire damage, small burst and sound in both, "immolates" in CoK only) decided 2026-12-25 and shared. DKK now shows the burst; CoK changes with C5c.
- Not checked by eye. Next: C5c.

Done 2026-12-25 (C5c, first part):
- C5c is split in two: start of turn, end of round, zero hit points and removal (this part); then the attack, damage, saving throw and movement conditions (1 to 6, 9 to 12, 14, 16, 18 and 20). The spell dispatcher's own effect services go with C6.
- `ChampionsEffectEngine` derives from the shared engine and registers CoK's own handlers. Conditions 7, 8, 13, 15, 17, 19, 21 and 24, effects that run out, `KillCreature`, and every effect removed in a fight go through it. `CombatConfusionEffectService` and `CombatSession.ApplyItemRemovalOuterLayer` are gone.
- In CoK as decided: EH-2 and EH-3 (coughing), EH-11 (end of Slow Poison, also in camp) and EH-12 (Immolate). CoK's burst uses its own fire picture, icon slot 23; DKK's slot 24 is the skull in CoK.
- Fixed in the shared engine, so in DKK too: an effect whose handler changed its own strength as it was removed stayed on the creature.
- Also new for the CoK player, all as in CoK's source: "goes mad!", "Arises in a new form", "gates in", "is stunned", "goes berserk", the evil stench and "The acid drains away.." lines show; a berserk creature turns on the nearest creature of either side; resistances count against explosions, zaps and acid pools; one explosion can set off the next; regeneration no longer stands a creature up during a fight.
- C#-required: Reflect Spell on an item taken off reflects nothing when no spell is being cast; the source acts on the spell cast last.
- Left for C6: the Immolate spell path still deals damage of no element and shows no burst.
- Not checked by eye.


Done 2026-12-25 (C5c, second part):
- CoK's attack roll, armor class, damage, on-hit, morale, attack rate and target refusal conditions (1 to 5, 10, 11, 16 to 18) run on the shared effect engine; saving throws made by effects use condition 12 on it. `CombatDefenderDamageEffectService` and `CombatPostHitEffectService` are gone.
- CoK now follows its own source where the port had differed: half damage and the magic weapon test read the fired or thrown item; EffCombatBonus no longer protects a defender; a paralyzing hit no longer ends the target's actions at once (its turn start does); the shown armor class is the stored one.
- Left for C6 with the spell dispatcher: conditions 6, 9 and 20 for spells, spell saving throws (`SavingThrowService`, `EffectModifierService`, `SavingThrowConditionService`, `RateEffectService`), and the dispatcher's own effect services.
- Not checked by eye.

Done 2026-12-25 (C6, first part):
- CoK follows the decided rules for Fear (MG-3), who may cast what (MG-4), Charm Monsters' side (MG-6) and the lightning bounce (MG-12). `docs/user/krynn/spells.md` describes each.
- Left in C6: spell damage, effects and saves onto the shared engine (conditions 6, 9 and 20), the MG-1 spells, MG-5, MG-7 to MG-11, MG-13, MG-14 and the Immolate spell path.
- Not checked by eye.

Done 2026-12-25 (C6, eighth part, the last):
- MG-1: CoK's Dispel Evil runs DKK's code, with DKK's effects 4 and 34 moved to `Krynn.Core`. CoK's own effect 4 (a monster's blinding breath) has its own number, `BlindBreathOrBolt` (155).
- The Immolate spell path is removed. No CoK spell has that effect; monsters that immolate do so at the start of their turn, which already follows EH-12.
- Not checked by eye.

Done 2026-12-25 (C6, seventh part):
- MG-14: both games' cone breaths run `Krynn.Core.Combat.Effects.BreathAttacks` with a table per game. CoK's breaths now take a cone (before, every enemy), dragons and acid spare their own side, and lightning breath follows the bolt's path.
- CoK's blinding breath and energy bolts (effect 4) keep their own routine.
- `CombatIncomingDamageEffectService` now has no caller outside tests and can be retired.
- MG-10 was already built: CoK uses the shared Choose Spell and Keep lists; slot and level limits stay per game.
- Left in C6: Dispel Evil and the Immolate spell path.
- Not checked by eye.

Done 2026-12-25 (C6, sixth part):
- MG-11: CoK's fireballs, Ice Storm, Stinking Cloud and Cloud Kill show DKK's burst after the bolt. CoK has no ice or cloud pictures, so only the fireballs use the fire burst (icon slot 23); the others use the sparkles (slot 22).
- MG-8, MG-12 and MG-13 were already built.
- Left in C6: MG-10 (spell menu), MG-14 (breath table), Dispel Evil and the Immolate spell path.
- Not checked by eye.

Done 2026-12-25 (C6, fifth part):
- MG-5: both games keep a cloud as DKK's record (`ModernGoldBox.Core.Combat.CombatCloud`), counted down each round for the caster level. DKK now shows "Creates a noxious cloud". CoK's effect 40 is no longer added.
- MG-1: CoK's Cloud Kill lays DKK's nine-cell cloud, with DKK's kill rule and computer-movement check. CoK has no art for it, so it uses the stinking cloud tile (arena terrain 66, the port's own number).
- CM-5: a body in a CoK cloud saves the ground beneath.
- EH-9: the record names the caster.
- Dispel Magic (user, 2026-12-25), both games: DKK's and DQK's cloud rolls (one for each cloud square in the 3x3, a resisting cloud can be tried again) against the cloud's cast level, with their odds bug below that level fixed; and DQK's rolling of every target, where CoK and DKK rolled the first target once per target.
- Not checked by eye.

Done 2026-12-25 (C6, fourth part):
- MG-1, the handlers that need nothing else: CoK's Cure Critical Wounds, Flame Strike, Slay Living, Entangle, Cone of Cold and (in camp) Raise Dead run DKK's code.
- Left of MG-1: Cause Critical Wounds and Cone blast keep CoK's content (no DKK handler to take), Animate Dead has none, Cloudkill goes with MG-5, Dispel Evil needs DKK's effect 4 and 34 handlers shared, and Feeblemind follows DQK in both games (decided 2026-12-25).
- Faerie Fire and Invisibility to Animals add DQK's effects in CoK and DKK (decided 2026-12-25). DQK's code tests the protected creature's type for the second one; the port tests the attacker's (decided 2026-12-25).
- Not checked by eye.

Done 2026-12-25 (C6, third part):
- In CoK fights, saving throws run condition 12 on the shared engine. Dragon breath saves now carry the element, so fire and cold resistance add to them. `SavingThrowService` is left for camp casts, yells and scripts.
- Not checked by eye.

Done 2026-12-25 (C6, second part):
- In CoK fights, spell damage (conditions 6 and 20) and the effect check (condition 9) run on the shared effect engine. Fixed in the shared engine, so in DKK too: after Reflect Spell, the damage and the effect still went to the reflecting creature.
- As in CoK's source now: magic resistance stops an effect that does no damage only while the last damage is 0 (`fxengine.pas:355`); Reflect Spell always rolls its d10.
- `CombatIncomingDamageEffectService` is left for the monster breaths (MG-14), `CombatEffectApplicationConditionService` for camp casts.
- Not checked by eye.

## C7 progress

Done 2026-12-25 (C7, first part):
- CB-12: a CoK creature fleeing in panic keeps effects 74 and 75. CB-13: CoK computer creatures flee one direction step on, as DKK.
- CB-8a: DKK's computer uses items, with CoK's `SelectItemToUse`. CB-8f: DKK's computer picks Cure Light Wounds targets with CoK's `FindCureTarget`.
- DKK gaps: a body placed when the fight began is not considered for healing; an item used by the computer shows no "Item:" line.
- Left in C7 after the first part: CB-8b to CB-8e, CH-12 and Alt-M in DKK.
- Not checked by eye.

Done 2026-12-25 (C7, second part):
- CB-8b to CB-8d and CH-12: CoK takes DKK's spell choice. The rating, the priority sort, the casting dice and the creature pick are `Krynn.Core.Combat.ComputerSpells`, used by both games over their own spell tables; CoK's two old services and their tests are gone.
- CoK items (CB-8a) are judged by the same rating.
- Left in C7: CB-8e (area aiming; a CoK area spell still takes one random enemy, or the caster when friendly) and Alt-M in DKK.
- Not checked by eye.

Done 2026-12-25 (C7, third part; C7 is complete):
- CB-8e: CoK's computer casts an area spell at the cell DKK's `AimAreaSpell` scores best (`ComputerSpells.AimArea`, both games), by memorized, delayed or item cast; with no cell worth it the spell is lost ("Spell Aborted"), as in DKK. A spell of area 8 itself (Lightning Bolt) still goes to a creature.
- An area cast no longer changes the CoK caster's combat target.
- Alt-M in DKK. The message stays up for the text delay and the fight waits for it.
- Not checked by eye.

## C8 progress

Done 2026-12-25 (C8, first part), all in CoK:
- PC-3: no treasure menu when no money or items are left. PC-4: the summary says whether treasure was found.
- PC-8: the end of a fight clears DKK's effects too, besides CoK's two extras.
- PC-7 needed no change: CoK works out "ready to train" whenever it draws a name. PC-1, PC-2 and PC-5 keep what each game already does. PC-6 (the claim-treasure question starts on Yes in both games) was built 2026-12-27.
- Not checked by eye.

Done 2026-12-25 (C8, second part), both games:
- CB-10: aging deaths as DKK (`combat.pas:116`, `123-185`; `effhndlr.pas:1057`). The rule and its messages are `Krynn.Core.Combat.AgingDeaths` (in `Krynn.Core`, not `ModernGoldBox.Core` as Q2 foresaw: only the Krynn games use it so far).
- The source's `agePassFlag` is kept on the character that aged (`AgedSinceFight`, not saved), so Haste cast in camp counts at the next fight.
- Fixed (user, 2026-12-25): the source joins "he" or "she" to "breathes deeply" with no space (`combat.pas:160`).
- The death happens between the second window and "dies from age", with the falling icon, as in the source.
- Not checked by eye.

## C9 progress

Done 2026-12-26:
- The choice `$24` makes (fight, vault, shop, temple or settle) is shared: `Krynn.Core.Scripting.EclCombatRouting`, used by CoK's `EclCombatRouter` and DKK's `ScriptMachine`. CoK passes no vault.
- DKK now recalculates every member after a fight or a settle step (`postcbt.pas:540-546`), as CoK already did.
- The vault (DKK) and the overlay and sound-driver calls (CoK) stay per game. Running CoK's fights through the shared loop is C9a.
- Not checked by eye.

## C9a progress

Done 2026-12-26 (step 1 of the move, no behavior change): the fight loop is `ModernGoldBox.Core.Combat.CombatLoop<TCreature>` with `ICombatLoopServices<TCreature>`; DKK uses it for `RoundCreature`. `ICombatCharacter` gained `Status`, and `CombatState` implements `ICombatRoundState`. Charm and the aging flag are asked of the game's services.

Done 2026-12-26 (step 2, no behavior change): `CombatMovement`, `CombatMap`, `TargetFinder`, `AimTargetList`, `AreaEffects` and their records (`AiProbe`, `DownedBody`, `SpellCloud`) are in `ModernGoldBox.Core.Combat`, generic over the creature. The map and cloud rules see a fight through `ICombatField<TCreature>`. The yell (effect 91) is a DKK override of `TargetFinder`. DKK's projects keep the old names through `global using` aliases.

Done 2026-12-26 (step 3, no behavior change): the computer turn is `ModernGoldBox.Core.Combat.CombatAi<TCreature>`. `ICombatAiServices<TCreature>` also answers what the turn reads of a character; DKK's answers are default members of its `ICombatAiServices`.

Done 2026-12-26 (step 4, no behavior change): the attack is `ModernGoldBox.Core.Combat.AttackResolver<TCreature, TWeapon>` (MakeAttack and ProcessAttackResult over `AttackRules`). DKK derives from it to read its characters, weapons and ammunition. `TerrainEffects` calls DKK's effect engine, so it moves with the spells; the move menu's rules (`CombatRules`) move with the manual actions.

Done 2026-12-26 (step 5, spells part 1, no behavior change): the casting core and the protection spells are `Krynn.Core.Combat.Spells.SpellCaster<TCreature>`. DKK's `SpellCaster` derives from it for its spell table, screens and items, and still holds the healing, damage, disabling, area, changing and monster families, which move one at a time.

Done 2026-12-26 (step 6, spells part 2, no behavior change): the healing and damage spells are in the shared `SpellCaster<TCreature>`, over `ISpellShapes` for the arena. Restoration stays a DKK override (MG-13: nothing for CoK until a level drain exists).

Done 2026-12-26 (step 7, spells part 3, no behavior change): the disabling spells are in the shared `SpellCaster<TCreature>`. The two Charm Person spells stay DKK's, because each game keeps its own rule (MG-2).

Done 2026-12-26 (step 8, spells part 4, no behavior change): the area and summoning spells are in the shared `SpellCaster<TCreature>`, over `ICombatField<TCreature>`; cloud terrain numbers come from the game's `ICombatPolicy`.

Done 2026-12-26 (step 9, spells part 5, no behavior change): the changing spells are in the shared `SpellCaster<TCreature>`. The monster attacks (gaze charm, stored fireball, the breaths) stay in DKK's `SpellCaster`: CoK's source writes them differently, with its own monster effects, so each game registers its own.

Done 2026-12-26 (step 10, manual actions part 1, no behavior change): the move menu, the attack, the aim menu's targets and cursor, and the commands that end a turn are `ModernGoldBox.Core.Combat.ManualActions<TCreature>`. DKK's `ManualActions` derives from it and still holds the command list, casting, items, turn undead and yell. `FightAiServices` and `FightServices` are DKK's wiring of the shared hooks, so they stay; CoK writes its own.

Done 2026-12-26 (step 11, manual actions part 2, no behavior change): spell targeting in a fight is `Krynn.Core.Combat.Spells.CombatSpellActions<TCreature>`, and the combat menu's commands, casting, turn undead and yell are `Krynn.Core.Combat.ManualActions<TCreature>` over the shared one. DKK's classes derive from them. Still DKK's alone: item use (its item records), the sweep and computer turn undead (`CombatSpecialActions`), and weapon and armor choice.

Done 2026-12-26 (step 12, no behavior change): turning undead and the sweep attack are `Krynn.Core.Combat.CombatSpecialActions<TCreature>`. Item use and weapon and armor choice stay per game: they work on each game's item records, and CoK has its own (`ItemUseService`, `EquipmentCommand`, `CombatAiEquipmentService`), which answer the shared hooks at the switch.

Done 2026-12-26: weapon and armor choice is now `Krynn.Core.Combat.WeaponAndArmorRules` for both games; item use still stays per game.

Done 2026-12-26 (C10 step 1, no behavior change): the arena view is `ModernGoldBox.Presentation.CombatView<TCreature>` with its missiles, bursts, flashes, falls and steps; it reads a fight through `ICombatScene<TCreature>` and pictures through `ICombatArt` and `IconImage`. The flight data (`FlightPath`, `MissileFrame`, `ScatterBurst`, `MoveStep<TCreature>`) is in `ModernGoldBox.Core.Combat`. DKK keeps the frame, the icon loading and `MissileFlight`, which says what flies for its items and spells; CoK's source is to be compared before any of that planning is shared. Still to move: the cue player, the creature panel and the menus (`CombatCuePlayer`, `PartyPanel`, `CombatControl`).

Done 2026-12-26 (C10 step 2, no behavior change): the cues (`CombatCue<TCreature>`, `CombatCueLog<TCreature>`) are in `ModernGoldBox.Core.Combat`; `CombatCuePlayer<TCreature>` and `CombatCreaturePanel` (CombatPrintCreatureInfo) are in `ModernGoldBox.Presentation`. The party list was already shared (`PartyRosterPanel`). DKK keeps its sounds and what the panel says about a creature. Still to move: the combat menus (`CombatControl`).

Done 2026-12-26 (C10 step 3, no behavior change): the combat menus are `ModernGoldBox.Presentation.CombatControl<TCreature>`, which drive a turn through `ICombatCommands<TCreature>` (`ModernGoldBox.Core.Combat`); `ManualActions` implements it. The cast, turned-creature and aim result types moved from `Krynn.Core` to `ModernGoldBox.Core`. DKK keeps spell and item names, what the panel says of a creature, the leadership window and the aging deaths. DKK's combat screens are now shared; what remains of C9a and C10 is switching CoK's rules and screens onto them.

### What stands between CoK and the shared loop

CoK's combat cannot switch to the loop until the parts below are shared. Sizes are DKK's code today.

| Part | Where it is | To do |
|---|---|---|
| Screens | `ModernGoldBox.Presentation` | Done; CoK implements the game's part of each at the switch |

Done 2026-12-26 (no behavior change): the free attacks, the guarders, the step, the flight and the enemies' highest movement are `ModernGoldBox.Core.Combat.CombatMoveReactions<TCreature>` over `IMoveReactionServices`, after comparing both games' `cbtacts.pas`; DKK's `FightAiServices` uses it. More of that class is rules that read the creature and should move the same way before CoK writes its services.

Done 2026-12-26 (no behavior change): the effect host's target lists, ranges, distance and saving throw are default members of `Krynn.Core.Combat.Effects.IKrynnFightHost<TCreature>`; DKK's `FightAiServices` implements it. The caster level was already shared (`Krynn.Core.Magic.CasterLevelRules`). `InflictDamage` is the same in both games' `charhlp.pas` and moves with the attack reporting.

Done 2026-12-26 (no behavior change): the report of an attack, "goes down" and the fall are `ModernGoldBox.Core.Combat.AttackReport<TCreature>`, and the damage rule of `InflictDamage` is `HitPointDamage`. Decided by the user 2026-12-26: CoK uses DKK's wording ("attacks", "-backstabs-", "and misses", "(from behind)", ", and is dying") where its source writes "Attacks", "-Backstabs-", "and Misses", "(from behind) " and "and is Dying". It takes effect at the switch, including the dying line of `ChampionsEffectTables`. CoK has no immunity flag that hides the dying and killed lines.

Done 2026-12-26 (no behavior change): of the computer turn's services, weapon range and the computer's and player's choice of attack are in `AttackResolver`, item use in `CombatSpellActions`, the morale and move-rate effects in `EffectEngine`, and the space-bar takeover in `Krynn.Core.Combat.QuickFightRelease`. The item tables, the memorized-spell slots and spending an item stay per game.

CoK's side of the shared loop is being built in `ChampionsOfKrynn.Core/Combat/Shared`; nothing in the game uses it until the switch. Done 2026-12-26: its fight state and attack (`ChampionsAttackResolver`: items, ammunition and thrown weapons, large targets, backstab, `InflictDamage`). `CombatantState` is already the shared loop's creature.

Done 2026-12-26 (no behavior change): CoK's effect engine and its CoK-only handlers ask `IChampionsFight` for the fight, not `CombatSession`, and take their effect host and messages as arguments, so the fight on the shared loop can run them. Next: that fight class, with the arena effects only CoK has (acid pools, explosions, disarming, gating in the dead).

Done 2026-12-26: `ChampionsOfKrynn.Core.Combat.Shared.ChampionsFight` is CoK's fight on the shared rules: target lists and vetoes, the effect engine, attacks and their reports, acid pools, exploding creatures, disarming and gating in the dead. Still to write: spells (with CoK's monster spells) and item use, the computer turn's and player's commands, and the loop's hooks. Unchecked until then: the fight as a whole runs only in tests.

**Done (CoK casting on the shared caster):** `ChampionsSpellCaster` (`ChampionsOfKrynn.Core/Combat/Shared/`) casts CoK's spells in a `ChampionsFight` through `Krynn.Core`'s `SpellCaster`, adding only what CoK has: Curse, the Cause spells, Protection from Good, CoK's Charm Person rule (MG-2), the Javelin of Lightning, Dust of Disappearance, the effect-74 miscast (CA-14, through a new `Miscasts` hook) and the cast line in DKK's words ("casts a spell", "Spell: name"; user, 2026-12-26). Spells both games have run DKK's code, as the MG decisions say. `SpellShapes` (cones, bursts and lightning) moved from DKK to `Krynn.Core`: the two sources match, and the bolt's rebound is DKK's in both (MG-12). Left for the next steps: the monsters' stored fireball, gaze and breaths, item use, what a cloud does to the creatures in it (with the turn's hooks), and the screen showing the bolts.

**Done (CoK monster attacks and target selection):** the lightning breath and the cone breaths moved into `Krynn.Core`'s `SpellCaster` (both games' code matches; each game gives its breath table, MG-14). `ChampionsSpellCaster` adds CoK's thrown fireball, blinding breath or energy bolts, and dispelling gaze. `ChampionsCombatSpellActions` and `ChampionsSpellRating` give a `ChampionsFight` the shared target selection, the computer's judgement and aim, casting times and item spells. The dispelling gaze is aimed at the creature's own target (`PORT DEFECT`: the source uses the last spell's targets). Left for the turns step: the computer turn and the player's menu that call these, spending a used item, and what a cloud does to the creatures in it.

Done 2026-12-26 (clouds and acid): `ConsiderTerrainEffects` is one
`Krynn.Core.Combat.TerrainEffects` for both games. CoK adds the cloud caster as
the current creature while the cloud's effect goes on, and the 1d6 of an acid
pool; `ChampionsFight.Terrain` serves it and the Stinking Cloud cast calls it.
The same step gave CoK's breaths 6, 83 and 84 their own numbers (see
`dkk/unified-ids.md`) and put CoK's Entangle under condition 7.

Done 2026-12-26 (computer turn): `ChampionsAiServices` runs the shared
`CombatAi` for CoK (decisions CB-2 to CB-15), with `ChampionsSpecialActions` for
turning undead and sweeping. Both games cast a begun spell with
`CombatSpellActions.CastBegun`; until now DKK's computer creatures began a slow
spell and never cast it (`FightAiServices.CastSpell` was empty, against DKK
`combatai.pas:67-72`). The switch has to pass the fight's settings
(`ChampionsAiSettings`) and show `ChampionsAiServices.Steps`.

Decided 2026-12-26 (user): both games use DKK's lowercase combat messages
("got away", "escape is blocked", "surrenders", "nothing happens", "is
destroyed", "guarding"). CoK's current combat and the new one both do. DKK now
prints the computer turn's panic, forced-to-flee and guarding lines, which were
missing.

Done 2026-12-26 (loop hooks): `ChampionsFightServices` runs CoK's fight on the
shared `CombatLoop` (leadership, turns, explosions after each turn, the end of a
round, aging deaths, cleanup). Both games now print "the air clears a
little..." when a cloud goes and "your teammate is dying" at the end of a round
(user, 2026-12-26: DKK's wording); DKK's port printed neither. The switch still
has to supply the screen hooks (`ManualTurn`, `ContinueBattle`, `ShowAging`),
place the starting bodies and show "(Silenced)" on the turn's panel.

Done 2026-12-26 (player's menu): `ChampionsManualActions` answers the shared combat menu (`ICombatCommands`) for CoK: the command choices,
moving, attacking, aiming, casting, items and scrolls, turning undead, the Kender's yell, bandaging and the victory cheat. The yell is
now `Krynn.Core.Combat.KenderTaunt` for both games, and both say "is bandaged" (DKK had no message). Still for the switch: the CoK
screen over `CombatControl`, which supplies `ItemName` and the `ManualTurn` hook.

Done 2026-12-26 (switch, part 1): `ChampionsFightSession` wires a CoK fight on the shared loop for a screen to step through, with
`ChampionsCombatControl`, `ChampionsCombatView` and `ChampionsCombatCuePlayer` over the shared screens. The aging-death pages and their
screen moved to `ModernGoldBox.*`, so both games use one. The game still runs the old combat. Left for the switch: CoK's tiles and
icons as `ICombatArt`, the missile and spell flights (`TakeMissiles` is raw), the leadership window, the MonoGame host on an indexed
canvas, setting up an encounter as a `ChampionsFight`, and the after-fight flow; then the old code goes.

Done 2026-12-26 (switch, part 2): `ChampionsCombatArt` gives the shared view CoK's tiles and icons, and `ChampionsFlightPaths` its
thrown weapons, spell bolts, lightning stretches, bursts and flames (`ChampionsFightSession.TakeFlights`). The flight path math moved to
`FlightPath.Between` in `ModernGoldBox.Core` for both games. Not shown yet: a reflected spell (`ChampionsFight.Reflections`).

Done 2026-12-26 (switch, part 3): `ChampionsFightScreen` runs a CoK fight on an indexed canvas over the shared screens, with no host:
stepping, showing what happened, the player's keys and clicks, and the leadership window (now `CombatControl.Announce` for both games).
Left for the host: the canvas in CoK's window, the combat frame and window frame (`ChampionsFightScreenSetup`), the character sheet,
item list and spell lists (`Control.ViewSheet`, `PickItem`, `PickSpell`, `PickScrollSpell`).

**Done (encounter setup and result).** `ChampionsEncounter.Create` (combatst.pas CombatStart) makes a `ChampionsFightSession` from the party, the script's monsters and the map or overland: statistics recalculated, everyone placed with an icon, the fallen's bodies laid. `ChampionsFightSession.Result` gives the screens after the fight the outcome, the thrown weapons and the banked weapons given back. Left: the MonoGame host, then deleting the old combat.

**Done (spell lists and frames).** The fight screen shows the full-screen spell lists itself (`ChampionsFightSpellList`), and `ChampionsFrames` draws the combat and list frames into a canvas. Left for the MonoGame host: the canvas layer, input, sound, the character sheet and item list (`CharacterViewCanvas`), and the end of the fight.

**Done (game window).** CoK's window now plays fights on the shared screens (`MonoGameFight`): its own canvases, the keys and mouse, the character sheet and item list, and the hand-over to the screens after the fight. **Not yet seen in a running game.** Done 2026-12-26 (old code removed, in part): `CombatEncounterCoordinator`, `CombatScreenSession`, `MonoGameCombat`, `EclCombatEventHandler`, many services only they used and their tests are deleted; git history before this has them. Done 2026-12-26 (old code removed, the rest): `CombatSession`, the services around it, their result records and events, and their tests are deleted. What live code still used moved to `GateInDeadAlliesRules` and `ScriptAttackRoll`; tests of live behavior moved onto the shared fight. The 34 routines the first removal left without evidence are checked and tested on the shared loop (`ChampionsSpellRoutineTests`); the 18 more that the second removal left without evidence are checked and tested too (`ChampionsSpellRoutineTests`, `ChampionsEffectRoutineTests`). Fixed on the way, both games: in a fight, the Silence, Prayer and Protection 10' auras now also come from monsters (CoK `fxengine.pas:318-337`, DKK `:282-301` walk the whole `partyHead` list). Older text in this and other status documents that names deleted classes is history. Not shown yet: the reflected-spell effect.

### CoK behavior the shared code must keep

These work in CoK today and are missing or different in DKK, so moving CoK across would lose them unless the shared code gains them first. Each is added to the shared code, which also gives it to DKK.

- Messages appear as each thing happens. Done 2026-12-26: the shared loop stops for the screen after each step, pose, missile and message (`PausableSteps`).
- A computer turn is shown pass by pass, and keys pressed during it are read (space, Alt-M, `2`). Done 2026-12-26, with the same mechanism.
- Using an item from the character sheet in a fight, and the Ready, Drop, Halve and Join choices. Done 2026-12-26: the combat menu's Use opens `UseItemMenu` (`CombatControl.PickItem`), and Use chosen there or from the sheet is cast by the fight; an item that leaves the turn open goes back to the list. A scroll's spell is picked on the full-screen list (`CombatControl.PickScrollSpell`).
- Combat start: stats recalculated, and item and spell effects that begin with a fight. Done 2026-12-26: `CombatLoop` calls `RecalcStats` for every creature, then conditions 8 and 22, then works out the monsters' hit points (`combatst.pas`, DKK 490 and 856-862; CoK 528). DKK now does this too: a displacement cloak is readied again at each fight.
- The "is dying" suffix, the falling animation on every death, the view following a long shot, and the four-cell cursor on a large creature. Done 2026-12-26: DKK's attacks print the dying line; every death already went through the one fall; CoK's port of `CombatAnimateMovingIcon` (with its CH-D7 guard) moved to `ModernGoldBox.Core.Combat` and the shared view plays it; the turn and target cursors take the creature's size.
- After each turn, explosions are processed (`combat.pas`, CoK); DKK has no such step. Done 2026-12-26 in the loop only: `ICombatLoopServices.AfterTurn` runs after each creature's turn and does nothing by default. CoK's services call its explosion processing (`CombatSession.ProcessExplosionQueue` today) at the switch.

### Decisions (user, 2026-12-26)

- CoK ends a fight as DKK does: as soon as a side is gone, not only at the end of the round. It takes effect when CoK moves onto the shared loop.
- Order: DKK's parts are shared first, then CoK's rules and screens switch together. CoK's old screens are never adapted to the loop, so C9a and C10 finish together.
