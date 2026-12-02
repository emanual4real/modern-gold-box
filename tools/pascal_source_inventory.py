#!/usr/bin/env python3
"""Inventory Pascal routines and match exact C# symbol names.

This tool is read-only with respect to source archives. It produces synthetic
tracking data under docs/ and does not inspect proprietary game content.
"""

from pathlib import Path
import re
from collections import defaultdict


ROOT = Path(__file__).resolve().parents[1]
PASCAL_DIR = ROOT / "origin source" / "champions-of-krynn" / "src"
C_SHARP_DIRS = [ROOT / "src", ROOT / "tools"]
OUTPUT_MD = ROOT / "docs" / "pascal-function-implementation-tracker.md"
OUTPUT_CSV = ROOT / "docs" / "pascal-function-implementation-tracker.csv"

ROUTINE_RE = re.compile(
    r"^\s*(?:function|procedure)\s+([A-Za-z_][A-Za-z0-9_]*)",
    re.IGNORECASE | re.MULTILINE,
)
C_SHARP_SYMBOL_RE = re.compile(
    r"\b[A-Za-z_][A-Za-z0-9_]*\b",
)


def normalize(name: str) -> str:
    return name.lower().replace("_", "")


def load_csharp_symbols() -> set[str]:
    symbols: set[str] = set()
    for directory in C_SHARP_DIRS:
        if not directory.exists():
            continue
        for path in directory.rglob("*.cs"):
            try:
                text = path.read_text(encoding="utf-8-sig")
            except (UnicodeDecodeError, OSError):
                continue
            symbols.update(
                normalize(match.group(0))
                for match in C_SHARP_SYMBOL_RE.finditer(text)
            )
    return symbols


def inventory_pascal() -> dict[str, list[str]]:
    unit_routines: dict[str, list[str]] = defaultdict(list)
    for path in sorted(PASCAL_DIR.glob("*.pas")):
        text = path.read_text(encoding="latin-1")
        routines = []
        seen = set()
        for match in ROUTINE_RE.finditer(text):
            name = match.group(1)
            key = normalize(name)
            if key not in seen:
                seen.add(key)
                routines.append(name)
        unit_routines[path.stem] = routines
    return dict(unit_routines)


def escape(value: str) -> str:
    return value.replace("|", "\\|")


def main() -> None:
    csharp_symbols = load_csharp_symbols()
    units = inventory_pascal()

    total = sum(len(routines) for routines in units.values())
    implemented = 0
    rows = []
    for unit, routines in units.items():
        for routine in routines:
            matched = normalize(routine) in csharp_symbols
            if matched:
                implemented += 1
            rows.append((unit, routine, "Implemented" if matched else "Not started"))

    percent = 100 * implemented / total if total else 0
    OUTPUT_MD.parent.mkdir(parents=True, exist_ok=True)

    lines = [
        "# Pascal Source Routine Implementation Tracker",
        "",
        "This file is generated from Pascal declarations and exact C# symbol matches.",
        "Do not treat a no-match result as proof that a routine is intentionally absent:",
        "it may have been split, renamed, folded into a service, or left for a later slice.",
        "",
        "## Summary",
        "",
        f"- Pascal units: {len(units)}",
        f"- Pascal routine declarations: {total}",
        f"- Exact C# symbol matches: {implemented}",
        f"- Exact-match implementation percentage: {percent:.1f}%",
        "",
        "Regenerate:",
        "",
        "```sh",
        "python3 tools/pascal_source_inventory.py",
        "```",
        "",
        "The exact-name status is intentionally conservative.",
        "Status meanings:",
        "",
        "- **Implemented**: the same normalized Pascal routine name appears in C#.",
        "- **Not started**: no exact C# name match was found.",
        "",
        "## Unit summary",
        "",
        "| Pascal unit | Routines | Exact C# matches | Exact-match % |",
        "|---|---:|---:|---:|",
    ]
    for unit in sorted(units):
        routines = units[unit]
        matches = sum(
            normalize(routine) in csharp_symbols
            for routine in routines
        )
        unit_percent = 100 * matches / len(routines) if routines else 0
        lines.append(
            f"| `{escape(unit)}.pas` | {len(routines)} | {matches} "
            f"| {unit_percent:.1f}% |"
        )

    lines.extend(["", "## Routine tracker", "", "| Pascal unit | Routine | Status |", "|---|---|---|"])
    for unit, routine, status in rows:
        lines.append(
            f"| `{escape(unit)}.pas` | `{escape(routine)}` | {status} |"
        )

    OUTPUT_MD.write_text("\n".join(lines) + "\n", encoding="utf-8")

    import csv
    with OUTPUT_CSV.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle, lineterminator="\n")
        writer.writerow(["Pascal unit", "Routine", "Status"])
        writer.writerows(rows)

    print(
        f"Wrote {OUTPUT_MD.relative_to(ROOT)} and "
        f"{OUTPUT_CSV.relative_to(ROOT)} "
        f"({implemented}/{total}, {percent:.1f}% exact matches)"
    )


if __name__ == "__main__":
    main()
