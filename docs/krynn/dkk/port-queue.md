# DKK port queue

An ordered work list. Each batch is one coherent slice: port the routines with tests from the Pascal, update
`pascal-routine-mapping.csv` and `combat-flow.md`, run `python3 tools/pascal_source_inventory.py`, run the Formats and Core
tests, commit. Tick the box in the commit. Names are the Pascal routines (`pascal-routine-mapping.csv` has the lines).
Rules in `CLAUDE.md` apply (PORT DEFECT, SOURCE DEFECT, Unimplemented comments).

Order: rules without a screen first (they are testable), then the spells that sit on them, then the screens.

## A. Rules the effects and spells share

- [x] A1 fxengine strength: StrClamp, StatBonus, StrengthModifier, StrengthEffectToStrength, AdjustForNewStrength, RecalcAbility
- [x] A2 fxengine effects: RemoveInvisibility, RemoveEffectWithMessage, CountDownAreaEffects, YellTaunt, RefreshExplosionMap
- [x] A3 charhlp rules: HasEffect, EnemyTeam, CountTeams, GetCasterLevel, CanLevelUp, PercentileRoll, AddItemCopy, RemoveSpell
- [x] A4 cbtmap geometry: CombatCellX, CombatCellY, GetIconSize, CombatSlot, IsValidCreatureLoc, ViewCoordsValid, CalcGridDeltas, GetIconTileDelta, ClampIconPosition, CreatureDowned, ResolveTerrain
- [x] A5 viewchar item rules: ToggleItemEffect (calls `EffectEngine.CallItemHandler`), JoinItem, HalveItem, CheckItemAvail, CannotCarryItem
- [x] A6 viewchar healing rules: CanHeal, CanCure, PaladinLayOnHands, PaladinCureDisease, BandageDying

## B. Spell machinery (magic.pas)

- [x] B1 spell lookups: SpellKnown, ClassCanCastSpell, CalcSpellRange, CalcSpellDuration, GenerateSpellList (list choice only; SpellSelection menu moved to F) (ItemReadable done in A5)
- [x] B2 target shapes: ClampCell, SetLine, CollectAlong, CollectConeTargets, LightningPath, LightningAttackAt
- [x] B3 casting core: CastSpell, ResolveSpell, ApplyEffectToTargets, CastOneSide, HasteSlowLogic, InitSpellFns, SpellNoEffect
- [x] B4 scrolls: RemoveSpellFromScroll, AddScrollSpellLine, InsertSpellEntry, AddScrollSpells, AddAllScrollSpells, SpellRemoveCurse
- [x] B5 cures and healing spells: Cure Light/Serious/Critical Wounds, Heal, HealSelf, Restoration, Resurrection, Raise Dead, Cure Blindness, Cure Disease, Neutralize Poison, Potion of Healing, CuredDisease
- [x] B6 protection spells: Bless, Barkskin, Protection, Shield, Iron Skin, Fire Shield, Resist Cold, Resist Fire, Globe and Minor Globe, Mirror Image, Blink, Immune Breath, Prayer
- [x] B7 damage spells: Magic Missile, Burning Hands, Shocking Grasp, Fireball, Lightning Bolt, Flame Strike, Ice Storm, Cone of Cold, Harm, Slay Living, Death Spell, Disintegrate, Wand of Magic Missiles, Fire Touch
- [x] B8 disabling spells: Sleep, Hold, Charm Person/Mammal, Charm Monsters, Mass Charm, Confusion, Fear, Silence, Slow, Haste, Potion of Speed, Entangle, Faerie Fire, Feeblemind, Power Word Stun, Power Word Blind, Cause Blindness, Irresistible Dance, Wand of Paralyzation
- [x] B9 area and summon spells: Stinking Cloud, Cloud Kill (CloudDispelled), Snake Charm, Sticks to Snakes, Spiritual Hammer, Dimension Door, Knock, Flesh to Stone, Stone to Flesh
- [x] B10 changing spells: Enlarge, Reduce, Strength, Giant Strength, Friends, Youth, Invisibility, Invisibility to Animals, Turn Invisible, Ray of Enfeeblement, Poison, Slow Poison, Bestow Curse, Dispel Magic, Dispel Evil, Detection, Potion effects
- [x] B11 monster attacks: EffStoredFireball, EffGazeCharm, EffBreatheLightning, EffDragonBreath

## C. Combat actions (no screen)

- [x] C1 spell rating for the AI: RateSpell, RateSpellTarget, PickSpellTarget, BuildAimTargets, AdvanceAimTarget
- [x] C2 combat spell casting: CastSpellCombat, SelectCombatTargets, AimAreaSpell, CheckAttackAlly (aim cursors and menus are section F)
- [x] C3 turn undead and leadership: FindTurnUndeadTarget, CombatTurnUndead, LeadershipRoll, UseLeadership, SweepAttack
- [x] C4 combat rules: AgingDeaths, MeleeAttack, ClearTarget, UndoMove, VictoryCheat
- [x] C5 after combat: DetermineLootExp, AwardExperience, DetermineCombatResults, LootTakeItemSelection
- [x] C6 messages: PrintCreatureMessage, AnnounceHealStatus, PrintCastSpellMsg, and the effect messages left as `// Unimplemented` (as a message service the screens fill in)

## D. Camp, money, time, save

- [x] D1 money: all 16 routines in `money`
- [x] D2 time: the 12 `gametime` routines
- [x] D3 camp: the 36 `camp` routines (rest, memorize, heal)
- [x] D4 save and load: `saveload` (11), `gameio` (11), `daxio` (20)
- [x] D5 shop and temple: `shop` (5), `temple` (11), `vault`
- [x] D6 character creation: `chargen` (20), wiring `ClassCalculator.RecalcClassStats` into the CoK import

## E. Map and exploration

- [x] E1 `pathing` (4), `maptiles` (4), `mapview` (4), `mapcurs` (2), `explore` (1), `view3d` (12)
- [x] E2 `eclvm` and `eclmenu` leftovers (the Partial rows)

## F. Screens and hardware (last)

- [x] F1 text and menus: `textrend` (23), `menucore` (42), `border` (8)
- [x] F2 combat screens: the rest of `cbtmap` (draw, palette, scroll), `charhlp` display routines, `combat` menus, `cbtacts` aim menus, `postcbt` menus, `viewchar` screens
- [x] F3 graphics and portraits: `blit` (28), `portrait` (6), `sym8x8`
- [x] F4 input: `mouse` (8), `joystick` (6)
- [x] F5 sound: `sounddrv` (8), `musdrv` (4), `music` (6)
- [x] F6 start-up: `intro` (4), `gameboot`, `gameinit` (3), `copyprot` (2), `heaperr`

## Decisions (2026-12-22)

- Copy protection (`copyprot`, camp RuleBookCheck/DecodeAnswer): TBD. The port skips it; the rows stay Not started until decided (camp.md CA-9).
- Saves: the port does not write the original DKK file format. Designed 2026-12-22 in [save-format.md](./save-format.md): one JSON file per character through `DkkCharacterRoster`.
