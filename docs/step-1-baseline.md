# Step 1: Porting Baseline

## Compatibility target

- Product: *Champions of Krynn*, DOS
- Initial release: v1.2
- Pascal reference location: `origin source/champions-of-krynn/`
- Pascal source revision: `bc5b8679b5ba2b5effa686de2ae07143c7019812`
- Reference branch: `main`
- C# solution: `ModernGoldBox.slnx`
- C# target: .NET 10

The Pascal source is the implementation being replaced. The C# port is a new
implementation whose acceptance is based on behavior and supported formats,
not identity with the original executables.

## Verified build baseline

The following command succeeded on 2026-11-30:

```sh
dotnet build ModernGoldBox.slnx --nologo
```

Result:

```text
Build succeeded.
0 Warning(s)
0 Error(s)
```

The available SDK at the time of verification was
`10.0.100-rc.2.25502.107`.

## Initial slice

The first implementation slice is:

1. Character and item domain types.
2. Bounded character and item format handling.
3. Deterministic camp state and commands.

Camp commands in scope are Cast, Memorize, Scribe, Display, Rest, Fix, Alter,
Save, and Exit.

Presentation, full exploration, ECL execution, and combat are deferred until
the headless domain, format, and camp foundations exist.

## Validation paths

Use the narrowest path that can prove the behavior:

1. **Automated C# tests** for pure rules, state transitions, valid boundaries,
   malformed inputs, and synthetic-format round trips.
2. **Reproducible source comparison** when the Pascal behavior can be executed
   with the historical toolchain. Compare normalized state or events; do not
   require matching executable bytes.
3. **User acceptance testing** when the source behavior cannot be executed in
   this environment. Each pending scenario must provide:
   - the starting state;
   - exact user action;
   - expected result;
   - supporting Pascal source location;
   - fields in the result that must be observed.

## First acceptance scenarios

| Scenario | Automated path | User acceptance path |
|---|---|---|
| Read and validate a synthetic character/item record | Add focused format tests for valid, boundary, truncated, and invalid data | Not expected |
| Round-trip established character/item fields | Add synthetic byte-level round-trip tests without proprietary data | Not expected |
| Execute each camp command against explicit session state | Add deterministic command and state-transition tests | Required only if behavior cannot be established from source |
| Preserve camp defect behavior | Add a named regression test for each confirmed defect | Required if source evidence conflicts or leaves the outcome ambiguous |
| Compare a complete camp flow | Add a headless integration scenario in C# | Ask the user to perform the same steps against the source-built or original program when local Pascal execution is unavailable |

Before implementation, each acceptance row must be expanded into concrete
cases naming its inputs, exact actions, expected state, and Pascal source
locations.

## Completion status

- [x] Target release selected.
- [x] Pascal source revision recorded.
- [x] C# solution location recorded.
- [x] C# solution builds successfully.
- [x] First porting slice selected.
- [x] Testing and user-acceptance paths defined.
- [x] First concrete acceptance cases written during Step 2.

Concrete acceptance cases now exist in the camp acceptance scenario, combat
acceptance scenario, ECL encounter acceptance scenario, parser round-trip
tests, and unified game-loop acceptance test. This updates the Step 1 tracking
item only; Step 1's reference-build objective for M0 still remains incomplete
because the exact historical toolchain is not available.

