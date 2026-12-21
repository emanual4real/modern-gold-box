# Turbo Pascal Random Compatibility Harness

## Scope

`TurboPascalRandom` is the deterministic `IRandom` adapter for Turbo Pascal
6-compatible sequence generation. It uses the 32-bit Borland generator:

```text
RandSeed = RandSeed * 0x08088405 + 1 (mod 2^32)
Random(range) = (RandSeed >> 16) mod range
```

The adapter translates `IRandom.Next(minimumInclusive, maximumInclusive)` to
the Pascal exclusive-upper range.

This sequence is **Verified** against the exact Turbo Pascal 6.0 1991
compiler/runtime on 2026-12-06. FPC's `-Mtp` mode was not accepted as
evidence because it produced a different sequence. See
[M0 toolchain probe](../../../../evidence/m0-toolchain-probe.md).

The C# implementation and its sequence tests are in
`src/ModernGoldBox.Engine/TurboPascalRandom.cs` and
`tests/ModernGoldBox.Engine.Tests/TurboPascalRandomTests.cs`.

## C# harness

```sh
dotnet run --project tools/ModernGoldBox.RandomHarness -- 0 10 100
```

Expected first values:

```text
0
56
29
76
86
17
85
3
95
96
```

For direct C# calls, the seed accepts decimal values from `0` to
`4294967295`, including negative signed-Int32 spellings such as `-1`.
For C#/Pascal comparison, use the shared Turbo Pascal `LongInt` subset
(`-2147483648` through `2147483647`).

## Reference Pascal harness

Compile `tools/TPRAND.PAS` with the exact Turbo Pascal 6.0 toolchain in the
historical `drive_c/` layout:

```text
TPC.EXE TPRAND.PAS
```

Run it with the same decimal seed, count, and range:

```text
TPRAND.EXE 0 10 100
```

Do not commit the compiler, its runtime units, or the generated executable.
Capture only the normalized numeric output. The command must be named and its
tool version recorded with the output before a behavior is promoted to
**Verified**.

## Comparison

Compare stdout line-for-line. The C# harness and Pascal harness intentionally
print only one integer per line, which avoids locale, debugger, and screen
format differences. Then use the recorded seed sequence in the behavior
scenario.
