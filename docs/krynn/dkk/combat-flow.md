# The COMBAT command (`$24`): Champions of Krynn and Death Knights of Krynn

Compared on 2026-12-22: CoK `eclvm.pas:909-1007` and DKK `eclvm.pas:955-1001`
(`tools/pascal_routine_compare.py`, 56% alike), plus the post-combat comparison in
[postcbt.md](./postcbt.md).

## Differences

| | CoK | DKK |
| --- | --- | --- |
| No monsters, vault | none | zone 0 `enterVault` (`$4D00`) opens the vault (`Vault.PoolVault`) before the shop |
| Shop and temple flags | `enterShop`, `enterTemple` | same; the shop is `$7F6C`, the temple `$7EE2` |
| Sound and overlays | stops and restarts the sound driver and primes the overlay of each unit around every branch | none (DKK has no overlays) |
| After a fight | `NpcTreasureShare` and `BankPoolClone` in `PostCombat` | neither exists |

The order inside the command is otherwise the same: no monsters and no duel picks
the vault, shop, temple or the settle step; otherwise the monsters are brought no
nearer than the wall ahead, the fight is run, then the settle step, then the duel
flag is cleared. The search flags then keep only bit 0.

## Port state (`ScriptMachine.Combat`)

Runs: the branch choice and its flags; `MonstersLoaded` (set by `$0B`, cleared only
by `$1C`) and `DuelFlag` (set by the host); the monster distance clamp; the settle
step's resets (`$7F70`, `$7F71`, `$7F72`, `$7EE3`, `$7EE6`, mirror duel) and result
byte (`$7EC7`: 0 won, 1 a monster got away, `$80` lost); the cleanup that counts
the monsters not up into `$7EC8`, sets `firstMonsterDown` and empties
`ScriptMachine.Monsters`.

It raises `VaultEvent`, `ShopEvent`, `TempleEvent`, `CombatEvent` (with the monsters)
and `PostCombatEvent` for the host. On the user's data, a walk through map 36 reaches
the vault, the temple and fights, and the opening's vision fight (12 monsters).

Done 2026-12-22: before the fight stand-in, `$24` builds the arena (the wilderness one overland, the dungeon one from
the map around the party) and starts the fight with `CombatStart.Begin`: creatures past the party size are not party
members, a friendly non-party creature without morale takes the zone's base, everyone is placed
(`CombatPlacement`), and the round counters and the hostile hit point percent are set. The result is
`CombatEvent.Start`. A monster that finds no square leaves the encounter. A dungeon fight with no map loaded has no
`Start`.

Unimplemented:

- The combat start effects (`COMBAT_START` and 22, `combatst.pas:858-859`) and the screen of `CombatStart`.
- The fight itself (`Combat.CombatMain`). The machine marks every monster defeated, so the
  party wins every fight and nothing but the count is recorded. This replaces a fight
  that does not exist, and is the largest gap.
- `DetermineCombatResults` (`postcbt.pas:140-232`): who ran, who lives and revives, the
  party's defeat, experience and loot. `PartyDefeated` is only what `$2E` set.
- `RecalcStats` of each member, the loot menu, the vault, shop and temple screens.
- The interface state, redraws and the overland cursor, which the host owns.
