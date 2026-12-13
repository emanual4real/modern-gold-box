# Champions of Krynn Modern Port instructions

## Project goal

This repository modernizes the Pascal game source in SSI's
*Champions of Krynn* into maintainable C#. Preserve game behavior and formats
while replacing obsolete Pascal/DOS architecture with modern, testable
components. Favor idiomatic C# over a literal line-by-line translation when
behavior remains equivalent.

Use `docs/PORTING_README.md` as the authoritative source for current project
direction; `docs/README.md` indexes the other documentation.
Use `archive/` as read-only historical reverse-engineering material and
evidence, not as a finished implementation or proof that a hypothesis is
complete.

## Git commits

Never create a Git commit without direct, explicit permission from the
operator for that commit. Do not treat staging or a request to continue as
permission to commit.

## Repository boundaries

- `archive/` contains prior reverse-engineering notes, tools, evidence, and
  prototype code that may inform new work. Never edit, delete, reformat, or
  generate files inside `archive/`.
- `origin source/` contains the reference game source for modernization. It is
  read-only: do not edit, patch, or reformat its source files. The historical
  build's expected `drive_c/`, `obj/`, and `build/logs/` areas are generated or
  externally supplied build inputs, not editable source.
- `original content/` contains original game files and content. It is
  read-only. Never copy its contents into another directory, generated output,
  fixture, commit, or documentation without asking the user first.
- Keep generated C# code, synthetic fixtures, decoded metadata, and research
  outputs separate from original and reference-source material.
- Useful material may be copied from `archive/` into the root-level
  `evidence/` or `tools/` directory. Maintain, update, and test the copied
  version there; leave the archived original unchanged.
- Do not modify or copy `origin source/` into the implementation tree. Read it
  as the source of truth for porting behavior, then implement equivalent logic
  in C#. When building the historical project, the documented DOS compiler
  tools may be placed only in its expected `drive_c/` layout and must remain
  uncommitted.
- `User Acceptance.md` contains the criteria and notes for user acceptance testing. Do not modify.

When an investigation requires original files:

- Inspect them read-only whenever possible.
- Use a disposable copy for any run, probe, editor, save, patch, or debugger
  operation that can write.
- Keep outputs bounded to metadata, hashes, checksums, traces, measurements,
  and non-proprietary synthetic fixtures unless copying is explicitly approved.
- Verify disposable copies or restored backups by hash; never assume a process
  left original content unchanged.

## Preferred implementation

### C# source organization

- Keep one public class, record, struct, interface, or enum per file.
- Name each file after its contained type.
- Keep closely related public static constant holders as individual types in
  separate files.
- Small private nested types may remain with their owning type when extracting
  them would reduce clarity.
- Keep one test class per file and name the file after the test class.
- Organize C# projects into domain folders and matching namespaces. Each
  namespace is an intentional boundary; do not leave domain types together at
  the project root merely because they compile together.
- For `ChampionsOfKrynn.Core`, place character state in `Characters`, item and
  economy state in `Items`, and spells/effects in `Magic`.

Use C# on .NET 10 for the primary implementation unless the task
clearly calls for another language.

Keep the projects independent:

- `src/ModernGoldBox.Engine/`: reusable deterministic rules and services, with
  no graphics, audio, file-system, DOS, or UI dependencies.
- `src/ModernGoldBox.Formats/`: reusable bounded archive and format
  primitives.
- `src/ModernGoldBox.Emulation/`: optional DOS-compatible I/O and behavior.
- `src/ModernGoldBox.Presentation/`: reusable rendering and input
  abstractions.
- `src/ChampionsOfKrynn.Core/`: game-specific deterministic state and rules.
- `src/ChampionsOfKrynn.Formats/`: game-specific records and formats.
- `src/ChampionsOfKrynn.Presentation/`: game-specific screens and interaction
  flow.
- `src/ModernGoldBox.App/`: application composition, lifecycle, and
  demonstration shells.
- `tests/`: focused tests for the corresponding projects.
- `fixtures/`: synthetic, non-proprietary test vectors. Create it when first
  needed; it does not exist yet.
- `docs/`: findings, assumptions, format notes, and reproducible evidence.
- `evidence/`: active evidence and analyses, including useful material copied
  out of `archive/`. Create it when first needed; it does not exist yet.
- `tools/`: active reusable research and development tools, including useful
  tools copied out of `archive/`.

Keep demonstration scaffolding (fixed weapons, fixed placements, synthetic
catalogs, console shells) in `ModernGoldBox.App` or in tests. A handler in a
library project takes equipment, placement, and catalogs from session state or
injected services. Scaffolding does not count toward port status.

Use named modern types instead of reproducing global state, unions, absolute
offsets, implicit packing, or pointer-heavy architecture. Preserve byte layouts
only at format boundaries. Use checked arithmetic, explicit widths, validation,
and documented error behavior for original limits and overflow.

Inject randomness, clocks, input, audio, saves, and other environmental
dependencies so behavior can be tested deterministically. Represent commands as
state transitions, events, or results rather than drawing directly from rule
code.

## Modernization workflow

1. Check `docs/PORTING_README.md`, relevant archived checklists and evidence,
   and any active root-level `evidence/` or `tools/` before implementing a
   system.
2. Separate an observation from an interpretation. Static matches, successful
   parsing, hashes, request traces, and debugger captures support a hypothesis
   but do not by themselves prove original semantics or exhaustive behavior.
3. Read the relevant Pascal units and identify their data models, dependencies,
   state transitions, side effects, and format boundaries.
4. Port the smallest coherent behavior slice into idiomatic C#; do not merely
   transliterate global variables, untyped memory, or Pascal control flow.
5. Build synthetic fixtures and focused tests for the ported behavior. Derive
   each expected value from the Pascal expression or table and cite the unit,
   routine, and lines. For a small input domain, test the whole domain rather
   than one sample.
6. Preserve compatibility at externally observable boundaries, including
   original record layouts, ordering, validation, and deterministic rules.
7. Validate against source-driven expectations and reproducible observations
   using disposable copies when original content is required.
8. Update only current documentation and root-level `evidence/` with results
   and remaining unknowns; never update archived checklists or evidence.
9. After completing an implementation slice or renaming source-driven behavior,
   regenerate both routine trackers:
   - Run `python3 tools/pascal_source_inventory.py`.
   - Do not run the tracker after every micro-edit; once per coherent slice or
     immediately before commit is sufficient.
   - Review changes to
     `docs/pascal-function-implementation-tracker.md` and
     `docs/pascal-function-implementation-tracker.csv`.
   - Do not edit the generated trackers by hand; the next run overwrites them.
   - Update evidence-backed status in `docs/pascal-routine-mapping.csv`.
     The mapping is the source of truth and contains the C# owner, focused
     test, Pascal source lines, and missing/stubbed behavior.
   - Do not infer status from a C# name. The generator never overwrites the
     mapping and reports a new Pascal routine as **Unmapped** until its row is
     added.
   - Stage the mapping and both generated trackers with the implementation.
10. Use the status values defined in Step 13 of `docs/PORTING_README.md`. Mark
    behavior **Implemented** only when the full behavior is ported and its
    tests are derived from cited Pascal lines, and **Verified** only after a
    reproducible reference comparison or user acceptance. Otherwise use
    **Partial** and name what is missing or stubbed.
11. Follow the dependency order in Step 9 of `docs/PORTING_README.md`. When a
    slice depends on an unported prerequisite, record the stub and the
    behaviors it leaves unverified in the affected status document.

The first recommended slice is deterministic character/item records and the
`camp.pas` behavior in `ChampionsOfKrynn.Formats` and `ChampionsOfKrynn.Core`,
before building a renderer.
Preserve and label known original defects during compatibility passes rather
than silently correcting them. Add a `// SOURCE DEFECT:` comment at the exact
compatibility code or test so the preserved defect is searchable later. An
intentional correction should be separately documented or configurable.

## Parsers and editors

- Reject truncated input, malformed lengths, invalid IDs, unsupported versions,
  and out-of-range values with explicit errors.
- Bound every read and allocation from untrusted file data.
- Add round-trip and malformed-input tests using synthetic data.
- Do not claim an inferred format is confirmed merely because observed files
  parse successfully.
- Do not overwrite an input. Require safe output paths and guard against writes
  to `origin source/` and `original content/`.
- Gate edits to fields with established meanings and valid ranges. Unknown
  fields must be preserved or left untouched, not guessed.
- Do not store decoded original assets or save-file contents as fixtures.

## Evidence standard

For each reverse-engineering or compatibility result, retain:

1. The observed behavior or format.
2. Reproducible commands, tool versions, source offsets, hashes, byte
   patterns, traces, or focused tests supporting it.
3. Conflicting, absent, and unverified evidence.
4. Confidence, assumptions, and the scope or version to which the result
   applies.
5. The smallest next experiment or implementation.

Keep evidence precise. Distinguish:

- source or static evidence from runtime observations;
- read requests from returned bytes;
- debugger-perturbed timing from normal timing;
- one supported release from all releases;
- a bounded scene observation from complete playback;
- a parsing hypothesis from verified game semantics.

Do not treat an emulator or calls into original runtime code as a native
implementation. Any emulator-backed path must be isolated and labeled as
research or compatibility support.

## Testing and validation

- Run the smallest relevant build and focused test set first, then broaden
  validation when needed.
- Keep ordinary tests synthetic and independent of locally owned game files.
- Make optional validation with user-supplied game data read-only or
  disposable-copy based.
- Test deterministic state transitions and reproducible parser round trips.
- Never change a test expectation to make a failing test pass without
  re-reading the Pascal source the expectation came from.
- Port a source ordering algorithm as written when its result depends on input
  order; do not substitute a library sort.
- Use `TurboPascalRandom` for deterministic scenarios intended to match Turbo
  Pascal `Random`. The paired C#/Pascal harnesses and procedure are documented
  in `docs/turbo-pascal-random-harness.md`. Do not mark randomized behavior
  **Verified** until the Pascal output is captured from the exact toolchain and
  compared line-for-line.
- Write smoke-test output to a temporary directory and remove it afterwards.
  Never write test output into `saves/` or commit runtime output.
- Compare normalized state or metadata rather than retaining proprietary
  pixels, decoded assets, or file payloads.
- Before editing source, inspect existing patterns and related code. Keep
  changes surgical and preserve established interfaces.