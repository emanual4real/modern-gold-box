# Champions of Krynn Modern Port instructions

## Project goal

This repository modernizes the Pascal game source in SSI's
*Champions of Krynn* into maintainable C#. Preserve game behavior and formats
while replacing obsolete Pascal/DOS architecture with modern, testable
components. Favor idiomatic C# over a literal line-by-line translation when
behavior remains equivalent.

Use `docs/PORTING_README.md` as the authoritative source for current project
direction.

## Repository boundaries

- `origin source/` is read-only source code.
- `original content/` is the read-only production game build.

## New Implementation

Use C# on .NET 10 for the primary implementation unless the task
clearly calls for another language.

Keep the projects independent:

- `src/ModernGoldBox.Engine/`: reusable deterministic rules and services, with
  no graphics, audio, file-system, DOS, or UI dependencies.
- `src/ModernGoldBox.Formats/`: reusable bounded archive and format
  primitives.
- `src/ModernGoldBox.Emulation/`: optional DOS-compatible I/O and behavior,
  including all sound emulation: the 8086 host for the original drivers, the
  sound-chip devices, and the sound-effect script player.
- `src/ModernGoldBox.Presentation/`: reusable rendering and input
  abstractions.
- `src/ModernGoldBox.App/`: developer CLI host (`--dev` party-save editor).
- `src/ChampionsOfKrynn.Core/`: game-specific deterministic state and rules.
- `src/ChampionsOfKrynn.Formats/`: game-specific records and formats.
- `src/ChampionsOfKrynn.Audio/`: game-specific sound: the sound-card choice
  and the embedded `sounddrv` effect data.
- `src/ChampionsOfKrynn.Presentation/`: game-specific screens and interaction
  flow. No sound code: screens send sound command ids only.
- `src/ChampionsOfKrynn.MonoGame/`: DesktopGL 2D presentation shell.
- `tests/`: focused tests for the corresponding projects.
- `fixtures/`: synthetic, non-proprietary test vectors. Create it when first
  needed; it does not exist yet.
- `docs/`: findings, assumptions, format notes, and reproducible evidence.
- `evidence/`: active evidence and analyses.
- `tools/`: active reusable research and development tools.

## Modernization workflow

1. Check `docs/PORTING_README.md` and the system's checklists before
   implementing a system: its files in `docs/pending/` and `docs/completed/`,
   or its single document in `docs/` (`effects.md`, `shop.md`, `temple.md`,
   `developer-tools.md`).
2. Fix or implement what is requested by the user. Comment every difference
   from the Pascal source and include the file name and line numbers of the
   original Pascal code:
   - `// PORT DEFECT:` anything that is implemented, but not the same way as
     the Pascal source, whether or not the difference is deliberate.
   - `// Unimplemented:` anything that has not been implemented.
3. Document every source defect with a `// SOURCE DEFECT:` comment that
   includes the file name and line numbers of the defect. Fix a source defect
   only when the user explicitly instructs it. The exception is a difference
   that moving from Pascal to C# requires, such as behavior that depends on
   freed or uninitialized memory or on out-of-range reads; document it the
   same way and state why C# requires it. Such a difference is not a port
   defect.
4. After completing an implementation slice or renaming source-driven behavior,
   regenerate the routine tracker:
   - Run `python3 tools/pascal_source_inventory.py`.
   - Do not run the tracker after every micro-edit; once per coherent slice or
     immediately before commit is sufficient.
   - Review changes to
     `docs/pascal-function-implementation-tracker.md`.
   - Do not edit the generated tracker by hand; the next run overwrites it.
   - Update evidence-backed status in `docs/pascal-routine-mapping.csv`, as
     described under "Routine tracker" in Step 13 of `docs/PORTING_README.md`.
     Do not infer status from a C# name.
   - Update the completed and pending docs, or the single subsystem document,
     appropriately.
5. Use the status values and their requirements defined in Step 13 of
   `docs/PORTING_README.md`.
6. Follow the dependency order in Step 9 of `docs/PORTING_README.md`. When a
   slice depends on an unported prerequisite, record the stub and the
   behaviors it leaves unverified in the affected status document.

## Testing and validation

- Base tests of ported behavior on the `origin source/` Pascal code (or its
  assembly), and tests of emulated hardware on that hardware's documented
  behavior.
- Run the smallest relevant build and focused test set first, then broaden
  validation when needed.
- Keep ordinary tests synthetic and independent of locally owned game files.
- Make optional validation with user-supplied game data read-only or
  disposable-copy based.
- Test deterministic state transitions and reproducible parser round trips.
- Never change a test expectation to make a failing test pass without
  re-reading the Pascal source the expectation came from.
