# M0 Toolchain Probe

## Date and environment

Date: 2026-12-06

Available toolchains:

- Free Pascal Compiler 3.3.1-22376-g84cd293940
- Target: Linux x86-64
- .NET SDK 10.0.404
- DOSBox-X available

The Free Pascal image provides TP/BP 7 language compatibility through
`fpc -Mtp`. It does not provide Borland `TPC.EXE`, `TURBO.TPL`, Turbo
Assembler, or EXEPACK.

## Random compatibility probe

Pascal harness:

```sh
fpc -Mtp -vw TPRAND.PAS
./TPRAND 0 10 100
```

FPC 3.3.1 output:

```text
87
60
66
76
36
37
75
64
61
58
```

C# harness:

```sh
dotnet run --project tools/ModernGoldBox.RandomHarness --no-restore -- 0 10 100
```

C# output:

```text
0
3
86
20
27
67
31
16
37
42
```

The sequences differ. Free Pascal's `-Mtp` mode is language compatibility,
not Borland Turbo Pascal 6 random-sequence compatibility. Do not use this
probe to mark `TurboPascalRandom` **Verified**.

## Historical reference build probe

Command:

```sh
cd "origin source/champions-of-krynn"
./build.sh
```

The script correctly stopped before modifying generated results and reported
the missing exact tool inputs on the first probe:

- `drive_c/TP6-1991/TPC.EXE`
- `drive_c/TP6-1991/TURBO.TPL`
- `drive_c/TASM/TASM.EXE`
- `drive_c/EXEPACK/EXEPACK.EXE`

The expected SHA-256 values for those tools remain defined by
`origin source/champions-of-krynn/build.sh`.

### Follow-up

`TASM.EXE` was extracted from the supplied Turbo Assembler 1.0 disk archive
and now matches the reconstruction hash exactly:

```text
754b70821e4bac4997f398e3bdcee0f046a42cc3dad89cfbe0138f67d5b6142b
```

An initial supplied `EXEPACK.EXE` was a 64-bit Windows PE console executable
with the wrong hash. A later root-level copy matched the required 16-bit DOS
binary and replaced it:

```text
568554322d29e46f79c0c760ac2391cb0689dc7acb9aed79a428194ec6fb83e7
```

A second build attempt therefore remains blocked on:

- `drive_c/TP6-1991/TPC.EXE`
- `drive_c/TP6-1991/TURBO.TPL`

The exact TASM and EXEPACK binaries are now present. The M0 build still
cannot start until the exact Turbo Pascal 6.0 compiler and runtime library
are supplied.

## Borland Reborn reconstruction option

`https://github.com/abedegno/borland-reborn` was checked on 2026-12-06.
It currently exposes only the Borland C++ 2.0 reconstruction (`bc20/`), one
`main` branch, and `bcc20-*` tags. No Turbo Pascal directory, `TPC.EXE`
source, or `TURBO.TPL` reconstruction exists there yet. The README names
Turbo versions as future work.

Therefore it cannot currently rebuild the required 1991 TP 6.0 compiler and
runtime library. Supplying its Borland C++ 2.0 source tree would not produce
the expected TPC/TPL hashes, because it is a different compiler family and
product release.

## Exact-toolchain M0 result

The 1991 archive was subsequently supplied. `TPC.EXE` and `TURBO.TPL` were
installed at the documented locations and matched the expected hashes.

Command:

```sh
cd "origin source/champions-of-krynn"
./build.sh
```

Result under DOSBox-X 2026.10.01:

```text
START.EXE  e087c20258cc87a06fb9db62a3898896b47c0b94796f748f72eb8986919ee384  identical to SSI's
GAME.OVR   c3f448c391ea860f97dec99ce88b0b8b0a4a7e807cf3b1f5a8f1515e2a7a0529  identical to SSI's
```

The paired random harness was compiled with that exact TP 6.0 copy and run
with seed 0, count 10, range 100. After CRLF normalization, its output was
identical to the C# harness:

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

Disassembling the exact generated `TPRAND.EXE` established the missing
scaling rule: after advancing `RandSeed`, Borland takes the high 16-bit word
and performs unsigned integer modulo by `range`. The prior multiply/high-32
assumption was incorrect and was fixed in `TurboPascalRandom`.

This closes the reference-tool and paired-harness blockers for M0. The
broader M0 source-revision record and acceptance process remain documented
in `PORTING_README.md`.

## M0 conclusion

The host now has a Turbo Pascal-compatible language compiler, but M0 still
requires the exact Borland Turbo Pascal 6.0 1991 command-line compiler,
runtime library, Turbo Assembler 1.0, and EXEPACK 4.06. The next M0 action is
to provide those tools in the documented `drive_c/` layout, then run the full
historical build and the paired random harness comparison.
