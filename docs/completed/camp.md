# Camp: completed work

Related: [pending](../pending/camp.md), [notes and defects](../reference/camp-notes.md).

## Completed behavior

| Pascal routine/concept | C# owner | Status | Tests |
|---|---|---|---|
| `CampSpellPrepTime` | `CampSpellPreparation` | Implemented | Pending memorized/scribed levels, level-0 behavior, 4/6-hour base, missing definitions |
| `ResetMemorize` | `CampSpellActivities.ResetMemorize` | Implemented | Pending-only clearing and prep reset |
| `ResetScribe` | `CampSpellActivities.ResetScribe` | Implemented | Scroll pending flags and normal-item exclusion |
| `ResetPartySpellActivities` | `CampSpellActivities.ResetParty` | Implemented | Multiple party members and camp lifecycle |
| `SpellSlotsRemaining` normal classes | `SpellSlotCalculator` | Implemented | Used/remaining counts and overfill |
| `SpellSlotsRemaining` special list | `SpellSlotCalculator` | Implemented | Deity allowances and spell IDs 101–107 |
| `CanDoSpellActivity` | `SpellActivityPolicy` | Implemented | Anti-magic, animated, and out-of-play states |
| `SortMemorizedSpells` | `SpellbookState.SortMemorized` | Implemented | Preserves pending state and source-style empty-first ordering |
| `CampMemorizeMenu` rule portion | `CampMemorizeCommand` | Implemented | Slots, bonus path, unknown spell, empty slot, sorting |
| `OrderMoveUp` / `OrderMoveDown` | `Party` | Implemented | Wraparound and selected-member movement |
| `CampDropMenu` rule portion | `CampCommandService.DropCurrent` / `CampScreenSession` | Implemented | Default-No confirmation, cancel relief, removal, active/out-of-play farewell text, and last-member quit flow |
| `CampDifficultyMenu` rule portion | `CampOptions` / `CampSession` / `KrynnWorldState` | Implemented | Valid 1–5 values load from and persist to source zone-0 word `$4CF4`, including legacy save round trips |
| `CampSpeedMenu` rule portion | `CampOptions` / `CampSession` / `CampScreenSession` | Implemented | Clamp 0–9, source status text, Up slows/Down speeds, current-member stability, Exit clear, and saved-world synchronization |
| Pictures/animation toggles | `CampOptions` | Intentionally deferred / Not applicable | DOS-era hardware/performance switches are not needed on current hardware. Compatibility flags remain in state, but no Pics/Animation-dependent rendering behavior will be implemented |
| Save cadence | `CampSession.RegisterSave` | Implemented | Tenth-save challenge |
| `NoncombatCastMenu` | `CampCastCommand` / `CampSpellHandlerDispatcher` / `CampScreenSession` | Implemented | Every source definition with camp targeting 1/2/4 and CombatOk 0/2 has a handler: healing/cures, detection/protection, Strength/Mirror/Prayer/Haste, item/potion spells, Dispel Magic, Fire Shield, and exact reconstructed no-ops. MonoGame selects exact memorized/scroll sources, resolves self/party/all-party targets, and presents combat-only and Hot/Cold decisions |
| Noncombat Cast target messages | `CampSpellHandlerDispatcher` / `CampScreenSession` / `MonoGameCamp` | Implemented | The caster message and each source-derived affected-target message are queued and displayed separately in the lower message window with source colors; healing, protection/detection, cure, dispel, blessing, invisibility, haste, and unaffected outcomes identify the target |
| First-level ability spells | `AbilityEffectSpellService` / `CampSpellHandlerDispatcher` | Implemented | Enlarge's 11-level Strength table and effect 12, Reduce's save/remove path, Friends' 2d4 Charisma effect, messages, replacement, item level, and Minor Globe behavior |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` | Implemented | Active lifecycle, request dispatch, exit cleanup |
| Character save files | `CharacterSaveWriter` / `CharacterSaveReader` | Implemented | Round trip, malformed lengths, bounded reads, no overwrite, protected paths |
| Modern save sidecar | `.cok` | Implemented | Versioned JSON for clock, healing carry, save cadence, and spell-preparation progress without changing legacy bytes |
| Party save coordination | `PartySaveWriter` / `PartySaveReader` | Implemented, modern | A-J manifests, ordered CHRDAT character bundles, selected member, round trip, overwrite and malformed-input guards |
| Console camp adapter | `ConsoleCampPresentation` / `ModernGoldBox.App` | Implemented | Command selection, party order, drop, options, save/load, cast, rest |
| Camp acceptance scenario | `CampAcceptanceScenarioTests` | Implemented | Rest timing/messages, spell completion/cast, and distinct A/B save-slot reload |
| Seven-component game clock | `GameClock` / `CampSession` | Implemented | Source scales, carry reporting, Rest/Fix time advancement |
| Camp effect display labels | `KnownEffectNames` / `ConsoleCampPresentation` | Implemented | Source-visible labels and hidden-effect filtering |
| Top-level phase state | `GameLoopSession` | Implemented | Camp, Exploration, Combat, PostCombat, Ended transitions with invalid-edge rejection |
| Character-derived cleric slots and saves | `CharacterDerivedStatCalculator` | Implemented, prerequisite slice | Source THAC0/save tables, current/earlier class participation, cleric slots, Wisdom bonuses, and equipped save item |
| Inventory-derived state | `CharacterInventoryCalculator` | Implemented, pure slice | Item count, quantity-aware item weight, equipped weight, hands, and coin encumbrance from an injected base-item catalog |

## Completed camp checklist items

- [x] Persist current zone junction phases through the main menu, exploration
      and town/ECL frames, combat frames, and character sheets. New games
      display the source initialization value 2 before and after entering the
      Hall; loaded saves retain their saved phase and counter words.
- [x] Keep one copy of the world zones. Exploration used to give the scripts
      a private copy of zones 0-2 and write it back over `KrynnWorldState`
      after every script or move, which undid whatever Camp had changed since
      the session started: the ornament phases and counters, game speed and
      difficulty. Entering the Hall was only the first script to run after a
      rest. `GbvmMemory` is now a view over the `KrynnWorldState` storage, as
      the source's single `zone0`/`zone1`/`zone2` are (`types.pas:441-512`).
      `M7WorldSaveAcceptanceTests.EnteringTheHallAfterRestingKeepsTheMoonPhases`
      reproduces the original failure.
- [x] User confirmed that a whole day of Rest healed the wounded Slot A
      character (`TEST`, 10/11 HP). This matches the source's 288
      five-minute steps before one hit point is restored.
- [x] Run Fix's silent rest (`camp.pas:1120`) through `CampRestProcess` and
      restore the saved rest time after uninterrupted completion.
- [x] Draw the position, direction, time, and `camping` line in the Camp
      frame. The same live state now refreshes after a stepped rest.
- [x] Draw the Camp top-border ornaments from the zone words. One day only
      advances their counters; the phases first change after 9, 2, and 7
      day carries respectively. Other screen adapters still need wiring.
- [x] Load the saved game speed (`saveload.pas:675`) into `CampOptions` and
      write camp speed changes back to the restored world state.
- [x] Add an exact rule-book question provider to the injectable copy-protection
      policy. The 50-entry source table and journal-only `Random(1)` defect are implemented, all 25 reachable journal questions have source-derived tests, and `RuleBookCheck` is injected into both production camp shells; exact runtime acceptance is still pending.
- [x] Port every camp-capable `magic.pas` spell definition into
      the headless dispatcher. Combat-map-only semantics stay in combat; item casting is
      injected when inventory recalculation requires a production catalog.
- [x] Review the documented Fix-loop defects: preserve deterministic timing
      guards and reject uninitialized state. Rejecting the repeated member
      values is a [port defect](../pending/camp.md).
- [x] Map active-effects display labels and spell names.
- [x] Implement the bounded original `SAVGAMx.DAT` load slice. The fixed
      payload, named `SAV/STF/SFX` party records, and source clock words load
      read-only; remaining opaque world semantics stay intentionally preserved.
- [x] Add a deterministic acceptance scenario for observable camp messages,
      timing, casting, and multi-slot persistence.

## Verification

- Headless Core camp tests: 159 passing.
- Item/character/save-format tests: 38 passing.
- Engine/binary primitive tests: 8 passing.
- Full solution build: 0 warnings, 0 errors.

## Camp ResolveSpell and condition 9 (2026-12-15)

Static source reading and focused tests, no runtime comparison.

- Before this, camp handlers modelled condition 9 as a Minor Globe check
  only. They now go through `CampSpellHandlerDispatcher.ResolveSpell` and
  `AddEffectWithMessage` (magic.pas:841-874, fxengine.pas:1035-1056). Each
  target, in list order, rolls its save when spellTbl's saveEffect is set
  and gets its own CalcSpellDuration, drawn before condition 9.
  `CombatEffectApplicationConditionService.Apply(Character, Character,
  ...)` then runs all of condition 9: magic resistance, reflection, Cancel
  Damage, the immunities and Minor Globe. The result is 'is Unaffected',
  or the timed first copy is replaced and the source message prints (none
  when the message is empty).
- Handlers moved onto it: Bless, Detection, Protection (52, 53, 54, 69,
  101 and the shared 19, 24, 30, 63, 88, 95, 96, 97), Resist Cold, Mirror
  Image (strength rolled before the duration), Spiritual Hammer, Prayer
  (it had no condition 9), Invisibility 10' Radius, Friends (2d4 first,
  then the caster's Charisma, magic.pas:1303-1304), Haste, Potion of
  Speed, and Fire Shield's two calls on the caster.
- Messages corrected: Shield 'is shielded', Resist Fire 'is fire
  resistant', Invisibility and Dust 'is invisible', Potion of Speed 'is
  Speedy' (or 'is Cured' on a Slowed target), and no message for 95-97.
  Each of these printed 'is protected' before.
- Enlarge and Reduce never run condition 9 (magic.pas:1255-1296), so a
  Minor Globe no longer stops them. Enlarge's failure is a lowercase 'is
  unaffected'; a failed Reduce prints nothing.
- PORT DEFECT kept: the camp runs the effect's add handler, which
  AddEffect does not (fxengine.pas:637-655), so Shield's armor class and
  Friends' Charisma show at once.
- PORT DEFECT kept: Bless, Prayer, Invisibility 10' Radius and Dust keep
  only the caster's side; the last three resolve every target in the
  source. Party members share one hostile byte in camp, so the two agree
  there.

Tests: `CampCastCommandTests.BlessConditionNineIsMoreThanMinorGlobe`,
`ResolveSpellHandlersUseTheirOwnMessage`, `ImmuneBreathPrintsNothing`,
`EnlargeAndReduceIgnoreMinorGlobe`, `PotionOfSpeedCuresSlowOrIsSpeedy`,
`FireShieldRunsConditionNineOnEachEffect`, plus the Haste tests.

