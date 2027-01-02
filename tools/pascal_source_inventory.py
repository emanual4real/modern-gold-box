#!/usr/bin/env python3
"""Merge the Pascal routine inventory with a hand-maintained mapping."""

import argparse
import csv
from dataclasses import dataclass
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[1]


@dataclass(frozen=True)
class Game:
    key: str
    source_folder: str

    @property
    def pascal_dir(self) -> Path:
        return ROOT / "origin source" / self.source_folder / "src"

    @property
    def mapping_csv(self) -> Path:
        return ROOT / "docs" / "dev" / "krynn" / self.key / "pascal-routine-mapping.csv"

    @property
    def output_md(self) -> Path:
        return (
            ROOT / "docs" / "dev" / "krynn" / self.key
            / "pascal-function-implementation-tracker.md"
        )


GAMES = {
    game.key: game
    for game in (
        Game("cok", "champions-of-krynn"),
        Game("dkk", "death-knights-of-krynn"),
    )
}

ROUTINE_RE = re.compile(
    r"^\s*(?:function|procedure)\s+([A-Za-z_][A-Za-z0-9_]*)",
    re.IGNORECASE | re.MULTILINE,
)
MAPPING_FIELDS = [
    "Pascal unit",
    "Routine",
    "Status",
    "C# owner",
    "Test",
    "Pascal source lines",
    "Notes",
]
ALLOWED_STATUSES = {
    "Not started",
    "Investigating",
    "Specified",
    "Partial",
    "Implemented",
    "Verified",
    "User acceptance pending",
    "Intentionally deferred",
    "Not applicable",
}
TRACKED_STATUSES = [
    "Implemented",
    "Verified",
    "Partial",
    "Specified",
    "Investigating",
    "Not started",
    "User acceptance pending",
    "Intentionally deferred",
    "Not applicable",
    "Unmapped",
]


@dataclass(frozen=True)
class Routine:
    unit: str
    name: str
    location: str


@dataclass(frozen=True)
class Mapping:
    status: str
    owner: str
    test: str
    source_lines: str
    notes: str


def normalize(value: str) -> str:
    return value.lower().replace("_", "")


def key(unit: str, routine: str) -> tuple[str, str]:
    return normalize(unit), normalize(routine)


def inventory_pascal(game: Game) -> list[Routine]:
    routines: list[Routine] = []
    for path in sorted(game.pascal_dir.glob("*.pas")):
        text = path.read_text(encoding="latin-1")
        seen: set[str] = set()
        for match in ROUTINE_RE.finditer(text):
            name = match.group(1)
            name_key = normalize(name)
            if name_key in seen:
                continue
            seen.add(name_key)
            line = text.count("\n", 0, match.start()) + 1
            routines.append(
                Routine(
                    path.stem,
                    name,
                    f"origin source/{game.source_folder}/src/"
                    f"{path.name}:{line}",
                )
            )
    return routines


def blank_mapping(routine: Routine) -> dict[str, str]:
    return {
        "Pascal unit": routine.unit,
        "Routine": routine.name,
        "Status": "Not started",
        "C# owner": "",
        "Test": "",
        "Pascal source lines": routine.location,
        "Notes": "",
    }


def initialize_mapping(game: Game, routines: list[Routine]) -> None:
    mapping_csv = game.mapping_csv
    if mapping_csv.exists():
        raise SystemExit(
            f"Refusing to overwrite existing {mapping_csv.relative_to(ROOT)}."
        )
    mapping_csv.parent.mkdir(parents=True, exist_ok=True)
    with mapping_csv.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(
            handle,
            fieldnames=MAPPING_FIELDS,
            lineterminator="\n",
        )
        writer.writeheader()
        writer.writerows(blank_mapping(routine) for routine in routines)
    print(
        f"Initialized {mapping_csv.relative_to(ROOT)} "
        f"with {len(routines)} Pascal routines."
    )


def load_mapping(game: Game) -> dict[tuple[str, str], Mapping]:
    mapping_csv = game.mapping_csv
    if not mapping_csv.exists():
        raise SystemExit(
            f"Missing {mapping_csv.relative_to(ROOT)}. "
            f"Run with --initialize-mapping {game.key} once."
        )

    with mapping_csv.open(newline="", encoding="utf-8") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames != MAPPING_FIELDS:
            raise SystemExit(
                "Mapping columns do not match the required schema: "
                + ", ".join(MAPPING_FIELDS)
            )

        mappings: dict[tuple[str, str], Mapping] = {}
        for row_number, row in enumerate(reader, start=2):
            if None in row or None in row.values():
                raise SystemExit(
                    f"Wrong column count at mapping row {row_number}; "
                    "quote fields that contain commas."
                )
            routine_key = key(row["Pascal unit"], row["Routine"])
            if routine_key in mappings:
                raise SystemExit(
                    f"Duplicate mapping at row {row_number}: "
                    f"{row['Pascal unit']}.{row['Routine']}"
                )
            status = row["Status"].strip()
            if status not in ALLOWED_STATUSES:
                raise SystemExit(
                    f"Invalid status at mapping row {row_number}: {status!r}"
                )
            mappings[routine_key] = Mapping(
                status=status,
                owner=row["C# owner"].strip(),
                test=row["Test"].strip(),
                source_lines=row["Pascal source lines"].strip(),
                notes=row["Notes"].strip(),
            )
        return mappings


def validate_evidence(
    routines: list[Routine],
    mappings: dict[tuple[str, str], Mapping],
) -> list[str]:
    source_keys = {
        key(routine.unit, routine.name)
        for routine in routines
    }
    stale = sorted(set(mappings) - source_keys)
    problems = [
        f"Stale mapping: {unit}.{routine}"
        for unit, routine in stale
    ]
    test_stems = {
        path.stem
        for path in (ROOT / "tests").rglob("*.cs")
    }

    for routine in routines:
        mapping = mappings.get(key(routine.unit, routine.name))
        if mapping is None:
            continue
        if mapping.status in {"Implemented", "Verified"}:
            if not mapping.owner:
                problems.append(
                    f"{routine.unit}.{routine.name}: "
                    f"{mapping.status} requires C# owner"
                )
            if not mapping.test:
                problems.append(
                    f"{routine.unit}.{routine.name}: "
                    f"{mapping.status} requires test evidence"
                )
            for test in mapping.test.split(";"):
                test = test.strip()
                if test and test not in test_stems:
                    problems.append(
                        f"{routine.unit}.{routine.name}: "
                        f"unknown test evidence {test!r}"
                    )
            if not mapping.source_lines:
                problems.append(
                    f"{routine.unit}.{routine.name}: "
                    f"{mapping.status} requires Pascal source lines"
                )
        if mapping.status == "Partial" and not mapping.notes:
            problems.append(
                f"{routine.unit}.{routine.name}: "
                "Partial requires a missing/stubbed behavior note"
            )
    return problems


def escape(value: str) -> str:
    return value.replace("|", "\\|")


def create_rows(
    routines: list[Routine],
    mappings: dict[tuple[str, str], Mapping],
) -> tuple[list[list[str]], int]:
    rows: list[list[str]] = []
    unmapped = 0
    for routine in routines:
        mapping = mappings.get(key(routine.unit, routine.name))
        if mapping is None:
            unmapped += 1
            rows.append(
                [
                    routine.unit,
                    routine.name,
                    "Unmapped",
                    "",
                    "",
                    routine.location,
                    "No row in pascal-routine-mapping.csv.",
                ]
            )
            continue
        rows.append(
            [
                routine.unit,
                routine.name,
                mapping.status,
                mapping.owner,
                mapping.test,
                mapping.source_lines or routine.location,
                mapping.notes,
            ]
        )
    return rows, unmapped


def write_markdown(game: Game, rows: list[list[str]], unmapped: int) -> None:
    status_counts = {
        status: sum(row[2] == status for row in rows)
        for status in TRACKED_STATUSES
    }
    units = sorted({row[0] for row in rows})
    source_units = sum(1 for _ in game.pascal_dir.glob("*.pas"))
    implemented = status_counts["Implemented"] + status_counts["Verified"]
    incomplete = status_counts["Partial"] + status_counts["Not started"]
    implemented_percent = implemented / len(rows) * 100 if rows else 0

    lines = [
        f"# Pascal Source Routine Implementation Tracker ({game.key.upper()})",
        "",
        "This file is generated from the Pascal inventory and the hand-maintained",
        "[routine mapping](./pascal-routine-mapping.csv). Identifier-name matching",
        "is not used. Do not edit this file by hand.",
        "",
        "## Summary",
        "",
        f"- Pascal units: {source_units}",
        f"- Units with routine declarations: {len(units)}",
        f"- Pascal routine declarations: {len(rows)}",
        f"- Implemented or Verified mappings: {implemented}",
        f"- Implemented or Verified percentage: {implemented_percent:.1f}%",
        f"- Partial or Not started mappings: {incomplete}",
        f"- Verified mappings: {status_counts['Verified']}",
        f"- Unmapped routines: {unmapped}",
        "",
        "| Status | Routines |",
        "|---|---:|",
    ]
    for status in TRACKED_STATUSES:
        lines.append(f"| {status} | {status_counts[status]} |")

    lines.extend(
        [
            "",
            "Regenerate:",
            "",
            "```sh",
            "python3 tools/pascal_source_inventory.py",
            "```",
            "",
            "Status requirements are defined in",
            "[CLAUDE.md](../../../../CLAUDE.md#status-values). A generated status is only as",
            "good as the evidence recorded in the mapping CSV. `Unmapped` means a",
            "Pascal routine has no source-of-truth mapping row yet. Routine counts",
            "measure declarations, not observable game completion: a Partial mapping",
            "is intentionally not counted as implemented, and no routine is Verified",
            "without reference comparison or user acceptance.",
            "",
            "## Unit summary",
            "",
            "| Pascal unit | Routines | Implemented/Verified | Partial | Unmapped |",
            "|---|---:|---:|---:|---:|",
        ]
    )
    for unit in units:
        unit_rows = [row for row in rows if row[0] == unit]
        complete = sum(
            row[2] in {"Implemented", "Verified"}
            for row in unit_rows
        )
        partial = sum(row[2] == "Partial" for row in unit_rows)
        missing = sum(row[2] == "Unmapped" for row in unit_rows)
        lines.append(
            f"| `{escape(unit)}.pas` | {len(unit_rows)} | {complete} "
            f"| {partial} | {missing} |"
        )

    lines.extend(
        [
            "",
            "## Routine tracker",
            "",
            "| Pascal unit | Routine | Status | C# owner | Test | Pascal source lines | Notes |",
            "|---|---|---|---|---|---|---|",
        ]
    )
    for row in rows:
        lines.append(
            "| "
            + " | ".join(
                f"`{escape(value)}`" if index in {0, 1, 5} and value else escape(value)
                for index, value in enumerate(row)
            )
            + " |"
        )

    game.output_md.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--initialize-mapping",
        choices=GAMES,
        help="Create a game's hand-maintained mapping when it does not yet exist.",
    )
    arguments = parser.parse_args()

    if arguments.initialize_mapping:
        game = GAMES[arguments.initialize_mapping]
        initialize_mapping(game, inventory_pascal(game))
        return

    # Check every game before writing any tracker.
    results = []
    problems = []
    for game in GAMES.values():
        routines = inventory_pascal(game)
        mappings = load_mapping(game)
        problems += [
            f"{game.key}: {problem}"
            for problem in validate_evidence(routines, mappings)
        ]
        results.append((game, routines, mappings))
    if problems:
        raise SystemExit("\n".join(problems))

    for game, routines, mappings in results:
        rows, unmapped = create_rows(routines, mappings)
        write_markdown(game, rows, unmapped)
        print(
            f"Wrote {game.output_md.relative_to(ROOT)} "
            f"from {len(mappings)} mapping rows; {unmapped} unmapped."
        )


if __name__ == "__main__":
    main()
