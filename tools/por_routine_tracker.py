#!/usr/bin/env python3
"""Check docs/dev/PoR/pascal-routine-mapping.csv and write the readable tracker.

The CSV is maintained by hand. This script checks that each routine id is in
the Pool of Radiance symbol registry, that the registry has no routine without
a row, and that each cited C# class and member exists under src/. It then
writes the tracker, including each row's owner layers. An Implemented or
Verified row also names the tests under tests/ that cover it.
"""

import collections
import csv
import re
import tomllib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPPING = ROOT / "docs" / "dev" / "PoR" / "pascal-routine-mapping.csv"
TRACKER = ROOT / "docs" / "dev" / "PoR" / "pascal-function-implementation-tracker.md"
SYMBOLS = ROOT / "origin source" / "poolrad-decomp" / "re" / "symbols.toml"
# Borland's own units (System, Crt, Dos, Overlay): not game code.
RUNTIME_UNITS = {"res00", "res01", "res13", "res14"}
LAYERS = ["ModernGoldBox", "Krynn", "ChampionsOfKrynn", "DeathKnightsOfKrynn",
          "PoolOfRadiance"]
FIELDS = ["Pascal unit", "Id", "Routine", "Status", "C# owner",
          "Test", "Pascal source lines", "Notes"]
STATUSES = ["Verified", "Implemented", "Partial", "Not started", "Not applicable"]
# Statuses that need an owner, and those that also need a test.
OWNED = {"Verified", "Implemented", "Partial"}
TESTED = {"Verified", "Implemented"}

TYPE_RE = re.compile(r"\b(?:class|record|struct|interface|enum)\s+(?:struct\s+)?([A-Z]\w*)")


def read_sources(folder: str) -> dict[str, list[tuple[str, str]]]:
    """Map each C# type name under `folder` to the (project, code) of its files."""
    types = collections.defaultdict(list)
    for path in (ROOT / folder).rglob("*.cs"):
        if {"bin", "obj"} & set(path.parts):
            continue
        code = "\n".join(
            line for line in path.read_text(encoding="utf-8-sig").splitlines()
            if not line.lstrip().startswith("//"))
        project = path.relative_to(ROOT / folder).parts[0].split(".")[0]
        for name in set(TYPE_RE.findall(code)):
            types[name].append((project, code))
    return types


def owner_layer(owner: str, types: dict) -> str | None:
    """The lowest layer declaring `Class` or `Class.Member`, or None."""
    name, _, member = owner.partition(".")
    files = types.get(name, [])
    if member:
        pattern = re.compile(
            rf"(?<![\w.]){member}\s*(?:<[^>]*>)?\s*(?:\(|\{{|=>|;|=|,|$)", re.M)
        files = [(project, code) for project, code in files if pattern.search(code)]
    projects = {project for project, _ in files}
    return next((layer for layer in LAYERS if layer in projects), None)


def cell(value: str) -> str:
    return value.replace("|", "\\|")


def main() -> None:
    with MAPPING.open(newline="", encoding="utf-8") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames != FIELDS:
            raise SystemExit("Mapping columns must be: " + ", ".join(FIELDS))
        rows = list(reader)

    registry = tomllib.loads(SYMBOLS.read_text(encoding="utf-8"))["routine"]
    expected = {r["id"]: r["name"] for r in registry if r["unit"] not in RUNTIME_UNITS}
    actual = {row["Id"]: row["Routine"] for row in rows}
    problems = [f"no row: {i} {n}" for i, n in expected.items() if i not in actual]
    problems += [f"not in registry: {i} {n}" for i, n in actual.items() if expected.get(i) != n]
    if len(actual) != len(rows):
        problems.append("duplicate ids")

    types = read_sources("src")
    tests = read_sources("tests")
    layers_of = {}
    for row in rows:
        label = f"{row['Id']} {row['Routine']}"
        owners = [o.strip() for o in row["C# owner"].split(";") if o.strip()]
        found = []
        for owner in owners:
            layer = owner_layer(owner, types)
            if layer is None:
                problems.append(f"{label}: owner not found: {owner}")
            found.append(layer)
        layers_of[row["Id"]] = "; ".join(layer for layer in LAYERS if layer in found)
        if row["Status"] not in STATUSES:
            problems.append(f"{label}: status {row['Status']!r}")
        cited = [c.strip() for c in row["Test"].split(";") if c.strip()]
        problems += [f"{label}: test not found: {c}" for c in cited
                     if owner_layer(c, tests) is None]
        if (row["Status"] in OWNED) != bool(owners):
            problems.append(f"{label}: exactly the {', '.join(sorted(OWNED))} rows name an owner")
        if (row["Status"] in TESTED) != bool(cited):
            problems.append(f"{label}: exactly the {', '.join(sorted(TESTED))} rows name a test")
    if problems:
        raise SystemExit("\n".join(problems))

    counts = collections.Counter(row["Status"] for row in rows)
    units = collections.defaultdict(list)
    for row in rows:
        units[row["Pascal unit"]].append(row)

    lines = [
        "# Pool of Radiance routine tracker",
        "",
        "Generated from [pascal-routine-mapping.csv](./pascal-routine-mapping.csv) by",
        "`python3 tools/por_routine_tracker.py`. Do not edit this file by hand.",
        "See [README.md](./README.md) for what the statuses mean.",
        "",
        f"Routines: {len(rows)}. " + ", ".join(f"{s}: {counts[s]}" for s in STATUSES) + ".",
        "",
        "| Unit | Routines | " + " | ".join(STATUSES) + " |",
        "|---|---:|" + "---:|" * len(STATUSES),
    ]
    for unit, members in units.items():
        by_status = collections.Counter(row["Status"] for row in members)
        lines.append(f"| [{unit}](#{unit}) | {len(members)} | "
                     + " | ".join(str(by_status[s]) for s in STATUSES) + " |")
    for unit, members in units.items():
        lines += ["", f"## {unit}", "",
                  "| Routine | Status | C# owner | Owner layers | Test | Notes |",
                  "|---|---|---|---|---|---|"]
        for row in members:
            lines.append("| " + " | ".join(cell(value) for value in (
                row["Routine"], row["Status"], row["C# owner"],
                layers_of[row["Id"]], row["Test"], row["Notes"])) + " |")
    TRACKER.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Wrote {TRACKER.relative_to(ROOT)}: {len(rows)} routines.")


if __name__ == "__main__":
    main()
