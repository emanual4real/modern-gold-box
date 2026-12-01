# ECL and Map Port Status

## Scope

The initial format slice covers synthetic, bounded ECL DAX payloads and GEO map
blocks. It does not read original game files or execute engine callbacks yet.

## Implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| ECL payload prefix/header | `EclScriptCodec` | Implemented | Two-byte discarded prefix, Zone-3 7680-byte bound, five literal-word entry points |
| Fixed ECL instruction operands | `EclScriptCodec.Decode` | Implemented | Source fixed-arity opcode table, bounded operands, explicit unsupported string handling |
| GBVM state/session | `GbvmMemory` / `EclRunState` / `EclSession` | Implemented | Raw banks 0-3, byte Zone 3, entry-point IP, bounded return stack, decoded stepping |
| Core ECL opcodes | `EclVirtualMachine` | Implemented, partial | EXIT, GOTO, GOSUB/RETURN, COMPARE, arithmetic, RANDOM, SAVE, conditional skips |
| GEO maps | `GeoMapCodec` | Implemented | Four 16x16 byte planes, exact-length round trip |

## Deferred

- DAX directory and resource extraction into the script/map codecs.
- Variable string operands and variable-count menu opcodes.
- GBVM memory ownership and instruction execution.
- Remaining ECL opcodes and engine callbacks.
- Original ECL opcode semantics, callbacks, and ECL-driven encounter setup.
- Renderer-facing GEO wall/event interpretation.

## Evidence

- `eclmenu.pas`: Zone-3 loading, two-byte payload skip, five entry points, and
  operand decoding.
- `c_gbvm.pas`: Zone-3 `0x8000..0x9DFF` address range.
- `types.pas`: five ECL entry points and four 16x16 GEO planes.

All current tests use synthetic, non-proprietary vectors.
