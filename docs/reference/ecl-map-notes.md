# ECL and map: scope, script defects and evidence

Related: [pending](../pending/ecl-map.md), [completed](../completed/ecl-map.md).

## Scope

The initial format slice covers synthetic, bounded ECL DAX payloads and GEO map
blocks. Its automated tests use synthetic data only; read-only checks against original
archives are described under [Production validation](#production-validation).

## Known script defects

These defects are in the original game's ECL script data, not in the Pascal
engine. The port runs the scripts unchanged and keeps the behavior.

### Vault deposit loses the remainder of a non-multiple of 100

- **Observed:** at the outpost vault (`ECL1.DAX` script 17), depositing 250
  steel takes 270 from the party and raises the balance by 200. The 50 left
  over from the last partial lot is lost. An amount below 100 is first raised
  to 100 (`$896E`-`$8975`).
- **Cause:** the accounting at `$897B`-`$89C1` adds the 20-steel fee to the
  typed amount, subtracts it again, credits `amount div 100` lots to the
  zone-0 balance word `$4C33`, then adds the fee back and charges the
  whole `amount + 20` to the pooled steel at `$7BAE`. The vault's
  greeting does say it accepts money only "in lots of 100 steel pieces", but
  the script does not reject or round other amounts.
- **Evidence:** static disassembly of the owned `ECL1.DAX` block 17 with the
  port's `EclScriptCodec`, and a run of the real script through
  `ExplorationSession` in a scratch harness (2026-12-12): a 250-steel
  deposit from 750 pooled steel left 480 and a balance of 2 lots ("YOU HAVE
  200 STEEL PIECES."). The synthetic test
  `ExplorationVaultTests.DepositChargesTheTypedAmountButCreditsWholeHundreds`
  reproduces the arithmetic and carries the `SOURCE DEFECT:` label.
- **Unverified:** not yet compared against the original game running in
  DOSBox. The analysis covers only this release's `ECL1.DAX`.

## Evidence

- `eclmenu.pas`: Zone-3 loading, two-byte payload skip, five entry points, and
  operand decoding.
- `eclvm.pas`: arithmetic, comparison, computed control flow, table access, and CLOCK semantics.
  CLOCK currently leaves time mutation to the owning engine and emits the
  resolved amount and unit in `EclExecutionResult`.
- `c_gbvm.pas`: Zone-3 `0x8000..0x9DFF` address range.
- `types.pas`: five ECL entry points and four 16x16 GEO planes.

All current tests use synthetic, non-proprietary vectors.

## Production validation

`tools/ModernGoldBox.Validation` reads supported original DAX archives
read-only and reports hashes, archive entry counts, and parse/shape outcomes.
It does not extract, print, or retain decoded proprietary payloads. Run it
against the `GAME/COK` directory from a user-owned copy.

The current owned-copy validation covers 15 archives: all 22 ECL scripts and
4,551 statically reachable instructions across 49 opcodes, 15 GEO entries, 88 monster character records,
44 monster effect entries, and 35 monster item entries. The first production
pass found and corrected raw numeric ECL entry operands, opaque monster-item
name fields, and the omitted class IDs 1, 11, 12, and 13.

The bounded execution pass starts all distinct production entry points with
zeroed named state, executes pure opcodes, and stops at the first external event.
All 110 paths reached 54 stops or 56 callback boundaries after 970 instructions,
with no pure VM failures. It maps the source pseudo-registers at `0xC04B`–`0xC05F`
without guessing unrelated addresses.

## Script 57 combat comparison

The modern normalized trace reaches ECL `COMBAT` at script address `0x8354`
after loading groups 2×ID 10, 4×ID 4, and 6×ID 31. The dedicated original
runtime trace enters opcode `$24` with script index `0x8354` (`33620`) and
advances to `0x8355` on handler entry. It opens `DUNGCOM.DAX` and
`RANDCOM.DAX` during the combat call and returns through the handler.
A mechanics probe snapshotted the 409-byte character list and bounded
`TCombatRec` fields only; its summaries omitted names, VGA data, payload bytes,
and hashes.

This supports parity at the ECL dispatch/resource boundary. It does not yet
prove battle-state or timing parity: the debugger perturbs timing, its sampled
VGA screens are not a complete playback trace, and file-open attempts do not
prove which payload bytes produced each visible state.

The fast-start mechanics probe, which skips title waits through BIOS injection,
captured 15 combatants at the original battle call: three party members and
twelve enemies. A later sampled state had eight in play, one Dead record, six
Gone records, and aggregate HP reduced from 361 to 218. The original starting
party HP values were 75, 48, and 40; enemy groups matched the ECL IDs and had
the expected 36, 18, and 9 HP distributions. The samples establish real
mechanics execution and state transitions, not a turn-for-turn replay.

A BPM write-watch run narrowed one original damage sequence to creature 60
(class 7): HP `75→73→67`, with both mutations occurring at the same observed
combat instruction `2F6A:25CF`. Another run differs because the Demo battle
uses random decisions, so the result is evidence for genuine HP mutation at
that instruction, not a deterministic expected transcript. The probe that
produced these observations depended on the deleted `archive/` folder and has
been removed, so they are a historical record.
