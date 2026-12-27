#!/usr/bin/env python3
"""Compare the Pascal routines of two games, ignoring comments and layout.

    python3 tools/pascal_routine_compare.py                 # counts per unit
    python3 tools/pascal_routine_compare.py view3d explore  # one line per routine
    python3 tools/pascal_routine_compare.py --show GetWallType
    python3 tools/pascal_routine_compare.py --games dkk por

Each routine of the first game is paired with one of the second by name (same
unit first), then by an identical token shape, then by a similar shape in the
same unit, and reported as:

  identical  same tokens, ignoring comments, case, layout and unit qualifiers
  renamed    the same once identifiers are renamed one-to-one
  different  anything else; the percentage is how much of the shape matches
  only-X     no counterpart found

"identical" and "renamed" describe the routine's own text. A note names each
constant it uses whose value differs, and each rename to check: a call to
another routine also reads as a rename. Types, variables, data tables reached
indirectly and assembly bodies are not compared. Nested routines are part of
their enclosing routine. Conditional compilation is not evaluated.
"""

import argparse
from collections import Counter
from dataclasses import dataclass
from difflib import SequenceMatcher
import re

from pascal_source_inventory import GAMES, ROOT, Game, normalize

# Pool of Radiance has its own routine tracker, so it is not in the inventory's games.
GAMES = GAMES | {"por": Game("por", "poolrad-decomp")}


TOKEN_RE = re.compile(
    r"""
    (?P<comment>\{.*?\}|\(\*.*?\*\))
  | (?P<string>(?:'(?:[^'\n]|'')*'|\#\$?[0-9A-Fa-f]+)+)
  | (?P<hex>\$[0-9A-Fa-f]+)
  | (?P<number>\d+(?:\.(?!\.)\d+)?(?:[eE][+-]?\d+)?)
  | (?P<name>[A-Za-z_][A-Za-z0-9_]*)
  | (?P<operator>:=|<=|>=|<>|\.\.|[^\s])
    """,
    re.VERBOSE | re.DOTALL,
)

KEYWORDS = frozenset("""
    absolute and array asm begin case const constructor destructor div do
    downto else end external false file for forward function goto if
    implementation in inherited inline interface interrupt label mod nil not
    object of or packed procedure program record repeat set shl shr string then
    to true type unit until uses var virtual while with xor
    assembler far near
    boolean byte char integer longint pointer real shortint word
""".split())

# The lowest shape similarity at which differently named routines are paired.
SIMILAR = 0.75

DECLARATION_KEYWORDS = {"const", "type", "var", "label", "procedure", "function", "begin", "asm"}


@dataclass(frozen=True)
class Token:
    text: str
    is_name: bool
    line: int


@dataclass(frozen=True)
class Routine:
    unit: str
    name: str
    path: str
    first_line: int
    last_line: int
    tokens: tuple[Token, ...]
    external: bool

    @property
    def texts(self) -> list[str]:
        return [token.text for token in self.tokens]

    @property
    def shape(self) -> tuple[str, ...]:
        return tuple("id" if token.is_name else token.text for token in self.tokens)


def tokenize(source: str) -> list[Token]:
    tokens = []
    line = 1
    position = 0
    for match in TOKEN_RE.finditer(source):
        line += source.count("\n", position, match.start())
        position = match.start()
        kind = match.lastgroup
        text = match.group()
        if kind == "comment":
            continue
        if kind == "hex":
            text = str(int(text[1:], 16))
        elif kind == "name":
            text = text.lower()
        tokens.append(Token(text, kind == "name" and text not in KEYWORDS, line))
    return tokens


def drop_noise(tokens: list[Token], units: set[str]) -> list[Token]:
    """Removes unit qualifiers and the optional ';' before end, else and until."""
    result: list[Token] = []
    index = 0
    while index < len(tokens):
        token = tokens[index]
        following = tokens[index + 1].text if index + 1 < len(tokens) else ""
        if token.text in units and following == "." and index + 2 < len(tokens) and tokens[index + 2].is_name:
            index += 2
            continue
        if not (token.text == ";" and following in {"end", "else", "until"}):
            result.append(token)
        index += 1
    return result


def block_end(tokens: list[Token], start: int) -> int:
    """The index of the end closing the begin, asm or record at start."""
    depth = 0
    in_asm = False
    in_record = 0
    for index in range(start, len(tokens)):
        text = tokens[index].text
        if in_asm:
            if text == "end":
                in_asm = False
                depth -= 1
        elif text == "asm":
            in_asm = True
            depth += 1
        elif text == "record":
            in_record += 1
            depth += 1
        elif text == "begin" or text == "case" and not in_record:
            depth += 1
        elif text == "end":
            depth -= 1
            in_record = max(0, in_record - 1)
        if depth == 0:
            return index
    return len(tokens) - 1


def header_end(tokens: list[Token], start: int) -> int:
    """The index of the ';' that ends the routine header at start."""
    depth = 0
    for index in range(start, len(tokens)):
        text = tokens[index].text
        if text == "(":
            depth += 1
        elif text == ")":
            depth -= 1
        elif text == ";" and depth == 0:
            return index
    return len(tokens) - 1


def routine_end(tokens: list[Token], start: int) -> tuple[int, str]:
    """The last token of the routine at start, and body, external or forward."""
    index = header_end(tokens, start) + 1
    while index < len(tokens):
        text = tokens[index].text
        if text in {"forward", "external"}:
            return header_end(tokens, index), text
        if text == "inline":
            return header_end(tokens, index), "body"
        if text in {"begin", "asm"}:
            return min(block_end(tokens, index) + 1, len(tokens) - 1), "body"
        if text == "record":
            index = block_end(tokens, index) + 1
        elif text in {"procedure", "function"} and tokens[index - 1].text not in {"=", ":"}:
            index = routine_end(tokens, index)[0] + 1
        else:
            index += 1
    return len(tokens) - 1, "body"


def parse_routines(unit: str, path: str, tokens: list[Token], units: set[str]) -> list[Routine]:
    texts = [token.text for token in tokens]
    index = texts.index("implementation") + 1 if "implementation" in texts else 0
    routines = []
    while index < len(tokens) - 1:
        if texts[index] not in {"procedure", "function"} or texts[index - 1] in {"=", ":"}:
            index += 1
            continue
        end, kind = routine_end(tokens, index)
        if kind != "forward":
            routines.append(Routine(
                unit,
                tokens[index + 1].text,
                path,
                tokens[index].line,
                tokens[end].line,
                tuple(drop_noise(tokens[index:end + 1], units)),
                kind == "external",
            ))
        index = end + 1
    return routines


def parse_constants(tokens: list[Token], units: set[str]) -> dict[str, str]:
    """Constants declared outside routine bodies, name to declared type and value."""
    constants: dict[str, str] = {}
    index = 0
    while index < len(tokens):
        if tokens[index].text in {"procedure", "function"}:
            index = header_end(tokens, index) + 1
            continue
        if tokens[index].text in {"begin", "asm"}:
            index = block_end(tokens, index) + 1
            continue
        if tokens[index].text != "const":
            index += 1
            continue
        index += 1
        while index < len(tokens) and tokens[index].text not in DECLARATION_KEYWORDS and tokens[index].is_name:
            end = index + 1
            depth = 0
            while end < len(tokens) and (depth or tokens[end].text != ";"):
                if tokens[end].text in {"(", "["}:
                    depth += 1
                elif tokens[end].text in {")", "]"}:
                    depth -= 1
                end += 1
            constants[tokens[index].text] = " ".join(
                token.text for token in drop_noise(tokens[index + 1:end], units))
            index = end + 1
    return constants


def load(game: Game) -> tuple[list[Routine], dict[str, str]]:
    paths = sorted(path for path in game.pascal_dir.rglob("*") if path.suffix.lower() == ".pas")
    units = {path.stem.lower() for path in paths}
    routines: list[Routine] = []
    constants: dict[str, str] = {}
    for path in paths:
        tokens = tokenize(path.read_text(encoding="latin-1"))
        constants |= parse_constants(tokens, units)
        routines += parse_routines(path.stem.lower(), str(path.relative_to(ROOT)), tokens, units)
    return routines, constants


def renames(first: Routine, second: Routine) -> dict[str, str] | None:
    """The one-to-one identifier renaming that turns first into second, if any."""
    if first.shape != second.shape:
        return None
    forward: dict[str, str] = {}
    backward: dict[str, str] = {}
    for a, b in zip(first.tokens, second.tokens):
        if a.is_name and (forward.setdefault(a.text, b.text) != b.text
                          or backward.setdefault(b.text, a.text) != a.text):
            return None
    return {a: b for a, b in forward.items() if a != b}


def similarity(a: Routine, b: Routine) -> float:
    return SequenceMatcher(None, a.shape, b.shape, autojunk=False).ratio()


def pair(first: list[Routine], second: list[Routine]) -> list[tuple[Routine | None, Routine | None]]:
    remaining = list(second)
    pairs: dict[Routine, Routine] = {}

    def take(routine: Routine, candidates: list[Routine]) -> None:
        if candidates:
            pairs[routine] = candidates[0]
            remaining.remove(candidates[0])

    for routine in first:
        take(routine, [other for other in remaining
                       if (other.unit, normalize(other.name)) == (routine.unit, normalize(routine.name))])
    for routine in first:
        if routine not in pairs:
            take(routine, [other for other in remaining if normalize(other.name) == normalize(routine.name)])
    # Renamed routines: only an unambiguous match of a body too long to coincide.
    shapes = Counter(routine.shape for routine in first if routine not in pairs)
    for routine in first:
        if routine not in pairs and len(routine.tokens) >= 40 and shapes[routine.shape] == 1:
            matches = [other for other in remaining if other.shape == routine.shape]
            if len(matches) == 1:
                take(routine, matches)
    # Renamed and edited: the closest shapes left in the same unit, best first.
    candidates = sorted(
        ((similarity(routine, other), routine, other)
         for routine in first if routine not in pairs and len(routine.tokens) >= 40
         for other in remaining if other.unit == routine.unit),
        key=lambda candidate: candidate[0],
        reverse=True)
    for ratio, routine, other in candidates:
        if ratio >= SIMILAR and routine not in pairs and other in remaining:
            take(routine, [other])
    return [(routine, pairs.get(routine)) for routine in first] + [(None, other) for other in remaining]


@dataclass(frozen=True)
class Comparison:
    first: Routine | None
    second: Routine | None
    status: str
    notes: str = ""

    @property
    def unit(self) -> str:
        return (self.first or self.second).unit


def compare(a: Routine | None, b: Routine | None,
            constants: list[dict[str, str]], keys: list[str]) -> Comparison:
    if a is None or b is None:
        return Comparison(a, b, f"only-{keys[0] if b is None else keys[1]}")
    notes = []
    mapping = renames(a, b)
    if a.texts == b.texts:
        status = "identical"
    elif mapping is not None:
        status = "renamed"
        notes.append("renames " + ", ".join(f"{old}>{new}" for old, new in sorted(mapping.items())))
    else:
        # Rounded down, so only the same shape shows 100%.
        status = f"different {int(similarity(a, b) * 100)}%"
    if status in {"identical", "renamed"}:
        # Constants are matched by the name each side uses.
        used = {(x.text, y.text) for x, y in zip(a.tokens, b.tokens) if x.is_name}
    else:
        names = {token.text for token in a.tokens} & {token.text for token in b.tokens}
        used = {(name, name) for name in names}
    changed = sorted(x for x, y in used
                     if x in constants[0] and y in constants[1] and constants[0][x] != constants[1][y])
    if changed:
        notes.append("constants differ: " + ", ".join(changed))
    if a.shape == b.shape and status.startswith("different"):
        notes.append("same shape, but names do not map one-to-one")
    if normalize(a.name) != normalize(b.name) and status.startswith("different"):
        notes.append("paired by similarity: check it is the same routine")
    if a.external or b.external:
        notes.append("external: assembly not compared")
    if a.unit != b.unit:
        notes.append(f"moved to {b.unit}")
    return Comparison(a, b, status, "; ".join(notes))


def location(routine: Routine | None) -> str:
    return "-" if routine is None else f"{routine.name}:{routine.first_line}-{routine.last_line}"


def show(comparison: Comparison) -> None:
    """Prints both sources of one pair without comments, so only code is read."""
    print(f"{comparison.status}" + (f" ({comparison.notes})" if comparison.notes else ""))
    for routine in (comparison.first, comparison.second):
        if routine is None:
            continue
        print(f"\n--- {routine.path}:{routine.first_line}-{routine.last_line}")
        source = (ROOT / routine.path).read_text(encoding="latin-1")
        source = TOKEN_RE.sub(
            lambda match: "\n" * match.group().count("\n") if match.lastgroup == "comment" else match.group(),
            source)
        for line in source.split("\n")[routine.first_line - 1:routine.last_line]:
            if line.strip():
                print(line.rstrip())


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("units", nargs="*", help="Units to list routine by routine.")
    parser.add_argument("--show", metavar="ROUTINE", help="Print both games' code for one routine.")
    parser.add_argument("--games", nargs=2, choices=GAMES, default=["cok", "dkk"])
    arguments = parser.parse_args()

    loaded = [load(GAMES[key]) for key in arguments.games]
    constants = [constants for _, constants in loaded]
    comparisons = [compare(a, b, constants, arguments.games) for a, b in pair(loaded[0][0], loaded[1][0])]

    if arguments.show:
        wanted = normalize(arguments.show)
        found = [c for c in comparisons
                 if any(r is not None and normalize(r.name) == wanted for r in (c.first, c.second))]
        if not found:
            raise SystemExit(f"No routine named {arguments.show}.")
        for comparison in found:
            show(comparison)
        return

    units = [unit.lower() for unit in arguments.units]
    unknown = set(units) - {c.unit for c in comparisons}
    if unknown:
        raise SystemExit("No routines in unit: " + ", ".join(sorted(unknown)))
    if units:
        for unit in units:
            print(f"== {unit}")
            for c in sorted((c for c in comparisons if c.unit == unit),
                            key=lambda c: (c.first or c.second).first_line):
                notes = f"  [{c.notes}]" if c.notes else ""
                print(f"{c.status:15} {location(c.first):36} {location(c.second):36}{notes}")
        return

    columns = ["identical", "renamed", "different", f"only-{arguments.games[0]}", f"only-{arguments.games[1]}"]
    print(f"{'unit':12}" + "".join(f"{column:>11}" for column in columns))
    totals: Counter[str] = Counter()
    for unit in sorted({c.unit for c in comparisons}):
        counts = Counter(c.status.split()[0] for c in comparisons if c.unit == unit)
        totals += counts
        print(f"{unit:12}" + "".join(f"{counts[column]:>11}" for column in columns))
    print(f"{'total':12}" + "".join(f"{totals[column]:>11}" for column in columns))


if __name__ == "__main__":
    main()
