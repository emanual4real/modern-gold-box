# DKK acceptance (D9)

Decided 2026-12-23: staged by system, as for CoK. One document per system in `pending/` while boxes are open; the user plays the system in a window
(`dotnet run --project src/ModernGoldBox.Desktop -- --game dkk`) and ticks each box. When every box is ticked the document moves to `completed/`.
Combat comes last. Nothing has been seen in a window yet (2026-12-23); each box below is "unit-tested, not seen".

| System | Document |
| --- | --- |
| Exploration | [exploration.md](./exploration.md) |
| Camp | [camp.md](./camp.md) |
| Town (shop, temple, vault, loot) | [town.md](./town.md) |
| Scripts | [scripts.md](./scripts.md) |
| Combat | [combat.md](./combat.md) |

Seeded by the unattended loop of 2026-12-23 from `loop-queue.md` (sections A and B), `remaining-work.md` and `compare/combat-flow.md`.

When you accept a system (every box ticked, the document moved to `completed/`), its Implemented routines in `pascal-routine-mapping.csv` become
Verified (decided 2026-12-23, G6; `PLAN.md` "Status values"). Partial rows stay Partial.
