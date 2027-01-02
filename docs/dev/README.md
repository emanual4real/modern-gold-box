# Development documents

Project goals and rules are in [CLAUDE.md](../../CLAUDE.md). Reproducible evidence and analyses
live in [evidence/](../../evidence/). Player documents are in [user/](../user/).

## Open work

| Game | Document |
|---|---|
| Champions of Krynn | [remaining-work.md](./krynn/cok/remaining-work.md) |
| Death Knights of Krynn | [remaining-work.md](./krynn/dkk/remaining-work.md) |
| Pool of Radiance | [remaining-work.md](./PoR/remaining-work.md) |

## General

| Document | Covers |
|---|---|
| [decisions.md](./decisions.md) | The user's recorded decisions |
| [running-and-building.md](./running-and-building.md) | Running the apps, the dev container, the historical Pascal build, and the original DOS game |
| [developer.md](./developer.md) | Developer commands: the in-game console, the save editor, every command, item types and spells |

## Porting

| Document | Covers |
|---|---|
| [PORTING_README.md](./krynn/cok/PORTING_README.md) | The *Champions of Krynn* porting workflow, architecture and language choice, baseline and Milestone 1 |
| [krynn/dkk/](./krynn/dkk/README.md) | *Death Knights of Krynn* source comparisons |
| [PoR/](./PoR/README.md) | *Pool of Radiance* source to C# mapping and plan |
| [PoD/pictures.md](./PoD/pictures.md) | *Pools of Darkness* picture formats |

Each game's `pascal-routine-mapping.csv` is the hand-maintained source of truth
for routine status. The `pascal-function-implementation-tracker.md` beside it is
generated; do not edit it by hand.
