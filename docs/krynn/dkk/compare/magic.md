# `magic.pas`: Champions of Krynn and Death Knights of Krynn (spells)

Sources compared 2026-12-24: CoK `magic.pas` (2747 lines), DKK `magic.pas` (2955). Method: `tools/pascal_routine_compare.py magic`, then every
spell routine present in both games diffed statement by statement and the ones that differ read in full. Part of the shared combat plan
([../../shared-combat-plan.md](../../shared-combat-plan.md)). The effect handlers the spells call are in [effhndlr.md](./effhndlr.md).

Spell tables stay per game (data), as `unified-ids.md` decided: which spells exist, their class and level, range, duration, save and AI
priority. This file compares what the spell routines do.

## Spells with the same behavior

About 50 spells are the same logic under renamed fields: Bless, Cure Light and Serious Wounds, Detect, Protection, Resist Cold and Fire,
Burning Hands, Shield, Shocking Grasp, Silence, Spiritual Hammer, Invisibility, Knock, Mirror Image, Ray of Enfeeblement, Cure and Cause
Blindness, Cure Disease, Prayer, Bestow Curse, Blink, Magic Missile, Sleep (same sleep-points budget), Hold (same save modifiers: -2 or -3
for one target, -1 for two, 0 for three or four), Enlarge and Reduce, Friends, Haste and Slow, Lightning Bolt, Giant Strength, Potions
of Speed and Healing, Wands, Neutralize Poison, Poison, Sticks to Snakes, Charm Monsters, Confusion, Dimension Door, Fumble, Ice Storm (except its element, MG-16),
Minor Globe, Dispel Magic (same chance formula; CoK adds a dual-class term), Strength (DKK adds Paladin to the 1d8 group), Remove Curse
(DKK's source removes effect 43 instead of Curse, 36: a SOURCE DEFECT the port already fixes, `SpellCaster.cs:356`). Snake Charm: the
user decided on 2026-12-21 that both games use CoK's spell (DKK's is empty); see `cok/completed/combat-spells.md`.

## Decisions

Proposed default: DKK. Fill in **Decision** with the user's answer.

| ID | Where | CoK | DKK | Effect on the player | Proposed | Decision |
|---|---|---|---|---|---|---|
| MG-1 | Spells whose combat handler is **empty in CoK's source** (`magic.pas` CoK 185-348, 1929, 2052-2090, 2233-2276), which the port casts and spends with no effect (`cok/completed/combat-spells.md`) | Cure Critical Wounds, Dispel Evil, Flame Strike, Raise Dead, Slay Living, Entangle, Faerie Fire, Invisibility to Animals, Cloudkill, Cone of Cold, Feeblemind, Restoration and Animate Dead do nothing in combat | DKK implements all but Animate Dead and the Cause spells; see the list below | In CoK combat these spells would start to work: Flame Strike deals 6d8 fire (save halves), Slay Living kills, Cone of Cold damages in a cone, and so on. This makes CoK clerics and mages noticeably stronger. CoK's camp casts (Cure Critical, Raise Dead) already work | DKK for each, or keep CoK's empty handlers: **your call per spell** | **Decided** (user, 2026-12-24): DKK code for both games (Animate Dead has no DKK code; Cause spells stay CoK content). 2026-12-25: in both games Faerie Fire and Invisibility to Animals add DQK's effects (13, armor class 2 worse; 153, attacks on an "animal" target -4) in place of effects 7 and 69. DQK `effects.c:671` tests the protected creature's type, so it does nothing for the party; decided 2026-12-25: test the attacker's. Also decided 2026-12-25: the forced save of the last Faerie Fire pick (CoK `magic.pas:1155-1159`, DKK 1264-1268) is a source bug, fixed in both games, for Charm Monsters too: only a pick past the selection budget (`cbtacts.pas:1170-1171`) is forced to save |
| MG-2 | Charm Person target test (`SpellCharmPerson`, CoK 1237, DKK 1380) | Unaffected if its type flags are above 1 or it is large | Unaffected only if it is a monster race without type bit 2, or large | In DKK more creatures can be charmed (non-monster races with type flags above 1; monsters that have bit 2); CoK alone charms monsters with type flags 0 or 1 | DKK | **Decided** (user, 2026-12-24): keep both rules for now: CoK keeps its `charType` test, DKK keeps its type-bit test, each as a per-game override; revisit later (creature lists given to the user 2026-12-24). Reconfirmed 2026-12-26, knowing DQK uses the DKK test: the rules stay separate |
| MG-3 | Fear (`SpellFear`, CoK 2147, DKK 2379) | A creature that saves badly always flees, even if it is immune and the Fear effect was not added | It flees only if the Fear effect was actually added | Creatures with Immune to Fear no longer run | DKK | **Decided** (user, 2026-12-24): DKK |
| MG-4 | Who may cast which spell (`ClassCanCastSpell`, CoK 466, DKK 532) | Cleric spells: Cleric, or Knight above level 5 (dual class counts). Druid spells: Ranger above level 6. Mage spells: Intelligence above 8, and not (a human in armor in combat) unless Ranger above 8; no Mage level needed | Cleric spells: Cleric, Knight above 5, or **Paladin above 8** (no dual class). Druid spells: Ranger above **7**. Mage spells: Intelligence above 8, not (human in armor in combat unless Ranger above 8), **and** Mage level above 0 or Ranger above 8 | A Ranger casts druid spells one level later. A character with no Mage level can no longer cast mage spells (from scrolls or items) with Intelligence above 8. Paladins cast cleric spells | DKK | **Decided** (user, 2026-12-24): DKK |
| MG-5 | Stinking Cloud and Cloudkill (`SpellStinkingCloud`, CoK 1440, DKK 1629) | The cloud is tied to a cloud-clearing effect on the caster (so it ends with the caster's effect), several clouds per caster are tracked, 4 cells, and "Creates a noxious cloud" shows with a pause | The cloud is its own record counted down each round for the caster level, so it lasts even if the caster falls; 4 cells for Stinking Cloud, 9 for Cloudkill; cells outside the arena are skipped; no message | The cloud keeps its length when the caster is knocked out; no "Creates a noxious cloud" line. EH-9 (who cast the cloud) is solved by the record's caster field | DKK (this also decides EH-9) | **Decided** (user, 2026-12-24): DKK cloud record, but keep the "Creates a noxious cloud" line (with its pause) in both games; resolves EH-9 |
| MG-6 | Charm Monsters strength (`ApplyEffectToTargets`, CoK 1137, DKK 1245) | Passes the caster's level only | Adds the caster's side (side x 128) to the level | The charm effect records which side cast it, as Charm Person does in both games | DKK | **Decided** (user, 2026-12-24): DKK |
| MG-7 | Fireball variants | One Fireball | Delay Blast Fireball adds the caster level to its damage | A DKK spell; no change for CoK | DKK content | **Decided** (user, 2026-12-24): DKK |
| MG-8 | Area "one side" spells in combat (`CastOneSide`, CoK 1175, DKK 1290) | The adjacent-enemy exclusion applies only to Bless (spells 1 and 105); Curse hits any enemy | The exclusion applies to every caller (only Bless calls it in DKK) | No change for Bless. Curse is CoK-only and stays unfiltered | Keep as a per-spell flag | **Decided** (user, 2026-12-24): Bless keeps the adjacent-enemy drop; Curse has none (a per-spell flag) |
| MG-9 | Feeblemind (`SpellFeeblemind`, DKK 2493) | Empty (MG-1) | Applies the "drain two levels" effect (DRAIN_TWO, 68) instead of Feeblemind (61); **a likely SOURCE DEFECT** noted in `unified-ids.md`, not observed in play | If DKK's is copied it drains levels rather than making the target feebleminded. Fix it for both games (Feeblemind) or copy DKK's | **Your call** | **Decided** (user, 2026-12-24): fix for both games; the spell applies Feeblemind (61), not DRAIN_TWO. 2026-12-25: in both games 61 has DQK's rule (Intelligence and Wisdom 3, no casting, until Heal), with DQK's save adjustment; CoK's exploding effect 68 is now unified 154 |

DKK's spells that CoK's source does nothing for, with what they do in DKK (the detail behind MG-1):
- Cure Critical Wounds: heals 3d8 plus 3, or 3 plus 1d8 for deity 4.
- Dispel Evil: adds the Dispelling Evil effect on the caster for a duration and prints "is affected".
- Flame Strike: 6d8 fire damage to one target, save for half.
- Raise Dead: a dead or animated target returns at 1 hit point and loses 1 base Constitution; poison removed; fails on Silvanesti and Qualinesti elves.
- Slay Living: kills unless it saves or has the death-immune flag (bit $08); otherwise 2d8+1 damage.
- Entangle: outdoors only; each target saves or is entangled for the spell's duration.
- Faerie Fire: highlights the targets (armor class effect through the Highlighted handler).
- Invisibility to Animals: applies its table effect.
- Cone of Cold: caster-level d4 plus caster level cold damage in a cone.
- Cloudkill: a nine-cell cloud (MG-5).
- Restoration (DKK has its own, `magic.pas:1459`): not read in full.

## Spells only one game has (content, kept per game unless you say otherwise)

- **Only in CoK:** Curse, Cause Light, Serious and Critical Wounds, Cause Disease, Animate Dead (empty), Javelin of Lightning, Dust of
  Disappearance, Cone blast, Immune to Paralysis, Heal Self (item), and the dragon and monster breath handlers (blind, fireball, poison, acid).
- **Only in DKK:** Barkskin, Charm Person or Mammal, Resurrection, Harm, Heal, Death Spell, Disintegrate, Globe of Invulnerability, Stone to
  Flesh, Flesh to Stone, Iron Skin, Youth, Fire Touch, Power Word Stun and Blind, Mass Charm, Irresistible Dance, Stored Fireball, Gaze Charm.

## The rest of `magic.pas` (read 2026-12-24)

Same behavior, no decision needed: `CollectConeTargets` (CoK 1000-1130, DKK 1095-1243; the line walk, the side rays and the target list
match step for step, only names and the ShortInt/Byte types differ; both pass an unused range to `WalkLine`), `LightningAttackAt` (CoK
1807, DKK 1932; CoK's `view3dFlag` and DKK's `inDungeon` both mean "in a dungeon, so walls reflect"), `SpellImmuneBreath`,
`SpellLightningBolt` (damage is Level d6 in both; DKK rolls it with `RollDamageDice`, which also records the dice count that Shock
healing reads, `fxengine.pas:677`; that is already part of the effects decisions).

| ID | Where | CoK | DKK | What the player sees | Proposed | Decision |
|---|---|---|---|---|---|---|
| MG-10 | `SpellSelection` and `GenerateSpellList` (CoK 489, 717; DKK 554, 775) | The camp spell menu has Cast, Memorize, Scribe and Learn; its menu also returns on the letters C, E, L, M or S (what calls it with them is not checked); a memorized list holds 58 slots; learning from the robe covers spell levels 1 to 4 | Adds a "keep these spells?" menu (type 5); closes only on Enter or Escape; 74 memorized slots; learning from the robe covers levels 1 to 8; the Memorize list is redrawn from the special-selection flag | The C/E/L/M/S letter exits go away in CoK; a CoK mage or cleric can hold more memorized spells and see higher-level robe spells **only if the CoK data has them** (not checked) | DKK for the screen and the keep menu; limits stay per-game data | **Decided** (user, 2026-12-24): DKK |
| MG-11 | `CastSpell` (CoK 907, DKK 992) | Plays a sound (fireball for 47, lightning for 51, otherwise one default), moves the spell icon to the target, nothing more | Same sounds, then draws a scatter animation after the spell icon lands: Stinking Cloud, Cloudkill, Fireball, Delay Blast Fireball and Ice Storm (the fireball art differs outdoors and in a dungeon) | In CoK the area spells would show an explosion or cloud at the target after the icon arrives; today CoK shows only the icon. CoK's 50% miscast with effect 74 is already decided in CA-14 | DKK animations for the matching CoK spells | **Decided** (user, 2026-12-24): DKK |
| MG-12 | `LightningPath` (CoK 1835, DKK 1954; 30% alike) | A bolt that hits a wall and bounces back pays a flat 8 extra distance units (4 cells), once, if the way back to the caster is 8 units or less. A segment that spends no distance would leave the budget unchanged, so the outer loop could repeat without end (**SOURCE DEFECT** candidate: no minimum, `magic.pas:1902-1906`; not seen in play) | The bounce pays the length of the leg itself again (doubles it), once, under the same 8-unit test; every step costs at least 2, so the loop always ends | Lightning Bolt and lightning breath travel a little differently after a bounce: the flat cost is bigger for a short leg, smaller for a long one (at most 8 in both). DKK cannot loop that way | DKK (its minimum step fixes the CoK defect; say if you want the CoK flat cost kept) | **Decided** (user, 2026-12-24): DKK (also fixes the CoK loop defect) |
| MG-13 | Restoration (DKK `SpellRestoration` 1459; CoK empty) | The CoK character record keeps only a count of drained levels and hit points (`drainedLevels`, `drainedHps`, `types.pas:308-310`), and no CoK source routine sets them; chargen reads them on a level gain | Keeps each class's earlier level, hit points and experience (`oldLevels`), and Restoration gives back the lost level that needs the least experience, a share of the hit points, and the earlier experience when only one level was lost | Under MG-1 CoK gets DKK's spell. A CoK character never loses a level in the source, so it would always find nothing to restore. CoK saves already drop `drainedLevels` when converted for DKK (`ChampionsCharacterImporter.cs:139`) | Cast DKK's spell in both games (it does nothing for CoK until a level drain exists); no CoK record change | **Decided** (user, 2026-12-24): DKK |
| MG-14 | Breath attacks (`EffDragonBreath`, `EffBreatheLightning`; CoK 2442-2578, DKK 2680-2780) | Cone breath: cold (effect 6, one breath, reach 8; effect 83, three breaths, reach 7) and fire (104, reach 9), all three cells wide. Lightning breath. CoK also has poison, acid and blinding/energy-bolt breaths and the Javelin of Lightning spell | Cone breath: acid (90, reach 6) and death (100, reach 8), one cell wide; fire (104, reach 9, three wide). Lightning breath. No poison, acid-cone or blind breath | Same mechanism in both: three breaths, damage equal to the monster's full hit points, a save halves it, the breath is skipped if an ally would be hit, the cone aim uses spell id 61 (CoK) or 36 (DKK) for its cursor (not checked what each looks like). Which breath a monster has is monster data | One shared breath routine driven by a per-game table (kind, reach, element, uses); each game keeps its own breaths, as with EH-7 | **Decided** (user, 2026-12-24): DKK: one shared breath routine whose table holds every breath of both games |
| MG-15 | Mage Bestow Curse, spell 100 (`gdconsts.pas` CoK 903-905, DKK 1964-1966) | Effect 0, range 0: curses no one | The same | The spell now works: cursed (-4 attack and saves), range 3, 3 a caster level, save negates | DQK (`spelltab.c:273`), with the curse message | **Decided** (user, 2026-12-26): as DQK, in both games, with the message |
| MG-16 | Ice Storm damage (`SpellIceStorm`, CoK 2223, DKK 2464) | Element 10: magic and cold | Element 8: magic only | Resist Cold halves it in CoK and does nothing in DKK | DKK | **Decided** (user, 2026-12-26): CoK, in both games |
| MG-17 | Remove Curse's message in camp (CoK `magic.pas:1714`, DKK 1846) | "is un-cursed" | "is uncursed" | Wording only; CoK combat already used DKK's | DKK | **Decided** (user, 2026-12-26): DKK, in both games |
| MG-18 | The wording and rules of CoK's other camp spells | "is fire resistant", "is Hasted", Potion of Speed "is Speedy"; Strength gives a Knight or Ranger no die (the camp refused); cold Fire Shield and Turn Invisible silent | "is fire-resistant", "is hasted" for both; Knights and Rangers get 1d8; "is protected" and "is invisible" | CoK combat already behaves this way | DKK | **Decided** (user, 2026-12-26): DKK, in both games. A spell an effect refuses still says "is Unaffected" |

### DKK spells not yet compared

`AddScrollSpells`, `AddAllScrollSpells` and the list insert (CoK 594-716, DKK 658-774) read the same. The only difference is that CoK also counts a dual-class cleric when it reads a scroll, which dual-class removal (2026-12-23) already settles. `magic.pas` is now fully compared.
`charhlp.pas` caster levels (CH-6 and CH-7, Knight and Ranger) are still open in `charhlp.md`.
