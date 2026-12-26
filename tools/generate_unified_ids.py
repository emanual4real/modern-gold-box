#!/usr/bin/env python3
"""Writes the shared SpellKind and EffectKind lists and Champions of Krynn's translation to them.

Numbers and names come from docs/krynn/dkk/unified-ids.md and the Pascal sources:
DKK numbers are the unified numbers; what only CoK has takes the numbers above them.
Run from the repository root: python3 tools/generate_unified_ids.py
"""
import os
import re

ORIGIN = "origin source"
DKK = f"{ORIGIN}/death-knights-of-krynn/src"
COK = f"{ORIGIN}/champions-of-krynn/src"


def pascal(text):
    words = re.findall(r"[A-Za-z0-9]+", text.replace("'", ""))
    return "".join(word[:1].upper() + word[1:].lower() if word.isupper() else word[:1].upper() + word[1:] for word in words)


def constants(path):
    found = {}
    for name, number in re.findall(r"^\s*([A-Z0-9_]+)\s*=\s*(\d+);", open(path, errors="ignore").read(), re.M):
        found.setdefault(int(number), name)
    return found


def unique(names):
    seen, result = {}, {}
    for number, name in names.items():
        seen[name] = seen.get(name, 0) + 1
    count = {}
    for number, name in sorted(names.items()):
        if seen[name] > 1:
            count[name] = count.get(name, 0) + 1
            name = f"{name}{count[name]}"
        result[number] = name
    return result


# ---- effects
EFFECT_ONLY_COK = {  # unified: (CoK number, name); unified-ids.md "Only in CoK"
    121: (2, "Curse"), 122: (9, "ProtectionFromGood"), 123: (13, "ReviveAsMad"),
    124: (32, "AnimateDeadTransformation"), 125: (34, "Disease"), 126: (40, "ClearStinkingCloud"),
    127: (43, "DiseaseStrengthLoss"), 128: (44, "DiseaseHitPointLoss"), 129: (46, "ProtectionFromGoodRadius"),
    130: (56, "RenewInvisibility"), 131: (57, "CombatBonus"), 132: (58, "TransformationEnd"),
    133: (59, "CancelDamage"), 134: (60, "ExplodeOnEnd"), 135: (61, "RingOfFireResistance"),
    136: (65, "WeakPoisonAttack"), 137: (66, "ZapAdjacentEnemy"), 138: (67, "DisarmAttacker"),
    139: (70, "AcidPoolOnFall"), 140: (74, "RandomDispelMagic"), 141: (75, "DragonSlayerWeapon"),
    142: (76, "GateInDeadAllies"), 143: (80, "DrainAcidPool"), 144: (81, "ParalyzingStrike"),
    145: (82, "FrightenAllEnemies"), 146: (87, "SlightPoisonAttack"), 147: (100, "HalfSlashingPiercing"),
    148: (101, "HolyWaterVulnerability"), 149: (106, "Stunned"), 150: (108, "LastingInvisibility"),
    151: (116, "PoisonResistance"), 152: (119, "MinusOneAttack"),
    # CoK's 4 is a monster's blinding breath or energy bolt (magic.pas:2736); 4 is DKK's Dispelling Evil.
    155: (4, "BlindBreathOrBolt"),
    # CoK's 6, 83 and 84 are monster breaths (magic.pas:2737-2740); DKK's are Entangled, resist cold/electricity and regenerate.
    156: (6, "ColdBreath"), 157: (83, "ShortColdBreath"), 158: (84, "PoisonBreath"),
}
EFFECT_RENUMBERED = {48: 70}  # CoK number -> unified (same meaning, other number)

dkk_effects = {n: pascal(name) for n, name in constants(f"{DKK}/includes/c_effect.pas").items()}
effects = {n: dkk_effects.get(n, f"Effect{n}") for n in range(1, 121)}
for unified, (_, name) in EFFECT_ONLY_COK.items():
    effects[unified] = name
effects[109] = "LayOnHandsUsed"  # effhndlr.pas (DKK) 1943-1944 handler names
effects[110] = "PaladinCureReset"
# DQK's effect 69 (effects.c:667-673, DQK). The number 69 is the paralyzing touch in CoK and DKK, so it gets one of its own.
effects[153] = "InvisibleToAnimals"
# CoK's 68 (effhndlr.pas:1503-1515) explodes a downed creature. It was folded into Feeblemind until Feeblemind got DQK's rule.
effects[154] = "ExplodeWhenDowned"
effects = unique(effects)

def cok_effect_numbers():
    """Effects Champions of Krynn has: those with a handler, and the numbers it uses without one."""
    consts = constants(f"{COK}/includes/c_effect.pas")
    text = open(f"{COK}/effhndlr.pas", errors="ignore").read()
    numbers = set()
    for token in re.findall(r"effectHandlers\[([\w.]+)\]", text):
        token = token.split(".")[-1]
        numbers.add(int(token) if token.isdigit() else next(n for n, name in consts.items() if name == token))
    return numbers | {4, 6, 78, 83, 84, 85, 90, 104}  # used by number with no handler (unified-ids.md sweep)


cok_effect_map = {n: n for n in sorted(cok_effect_numbers())}
for unified, (cok, _) in EFFECT_ONLY_COK.items():
    cok_effect_map[cok] = unified
cok_effect_map.update(EFFECT_RENUMBERED)
# Effects CoK's source does not have, which its spells now add (DECIDED, user, 2026-12-25): CoK numbers past its own, for saves.
cok_effect_map.update({68: 154, 120: 13, 121: 153, 122: 61, 123: 4, 124: 34, 125: 6})

# ---- spells
SPELL_COK_ONLY = {  # unified: (CoK number, name)
    115: (2, "Curse"), 116: (4, "CauseLightWounds"), 117: (7, "ProtectionFromGoodCleric"),
    118: (17, "ProtectionFromGoodMage"), 119: (40, "CauseDisease"), 120: (53, "ProtectionFromGoodRadius"),
    121: (60, "ItemSpell60"), 122: (63, "ReflectSpellItem"), 123: (66, "CauseSeriousWounds"),
    124: (72, "CauseCriticalWounds"), 125: (90, "AnimateDeadDruid"), 126: (98, "ItemSpell98"),
}
SPELL_RENUMBERED = {56: 17}  # CoK Restoration is DKK 17


def spell_names(root):
    text = open(f"{root}/gdconsts.pas", errors="ignore").read()
    segment = text[text.index("spellNames"):]
    segment = segment[segment.index("("):]
    segment = segment[: segment.index(");")]
    return re.findall(r"'((?:[^']|'')*)'", segment)


dkk_spell_consts = constants(f"{DKK}/includes/c_spell.pas")
dkk_spell_names = spell_names(DKK)
spells = {}
for n in range(1, 115):
    if n in dkk_spell_consts:
        spells[n] = pascal(dkk_spell_consts[n])
    elif dkk_spell_names[n - 1]:
        spells[n] = pascal(dkk_spell_names[n - 1])
    else:
        spells[n] = "AnimateDead" if n == 36 else f"Spell{n}"
for unified, (_, name) in SPELL_COK_ONLY.items():
    spells[unified] = name
spells = {n: "Resurrection" if name == "Ressurection" else name for n, name in spells.items()}  # DKK spells it "Ressurection"
spells = unique(spells)

cok_spell_map = {n: n for n in range(1, 108)}
for unified, (cok, _) in SPELL_COK_ONLY.items():
    cok_spell_map[cok] = unified
cok_spell_map.update(SPELL_RENUMBERED)
assert len(set(cok_spell_map.values())) == len(cok_spell_map), "two CoK spells share a unified id"
assert len(set(cok_effect_map.values())) == len(cok_effect_map), "two CoK effects share a unified id"
# CoK numbers 1-107 present in CoK with no entry above 107/120 are identities by construction.


def enum(name, doc, names):
    lines = [f"namespace ModernGoldBox.Core.Magic;", "", "/// <summary>", f"/// {doc}", "/// </summary>",
             "/// <remarks>Generated by tools/generate_unified_ids.py; see docs/krynn/dkk/unified-ids.md.</remarks>",
             f"public enum {name} : byte", "{", "    None = 0,"]
    lines += [f"    {names[n]} = {n}," for n in sorted(names)]
    lines.append("}")
    return "\n".join(lines) + "\n"


open("src/ModernGoldBox.Core/Magic/EffectKind.cs", "w").write(enum(
    "EffectKind", "One identity for each effect of the Krynn games: Death Knights of Krynn's numbers, then what only Champions of Krynn has.", effects))
# The deity gifts (spell numbers 101-107, cast class 2) belong to Krynn.Core; the generic list leaves those numbers free.
KRYNN_GIFT_IDS = range(101, 108)
open("src/ModernGoldBox.Core/Magic/SpellKind.cs", "w").write(enum(
    "SpellKind",
    "One identity for each spell of the Gold Box games: Death Knights of Krynn's numbers, then what only Champions of Krynn has. "
    "Numbers 101 to 107 are not listed here: they are the Krynn deity gifts, defined by Krynn.Core.KrynnSpells.",
    {n: name for n, name in spells.items() if n not in KRYNN_GIFT_IDS}))
gift_lines = "\n".join(f"    public const SpellKind {spells[n]} = (SpellKind){n};" for n in KRYNN_GIFT_IDS)
gift_all = ", ".join(spells[n] for n in KRYNN_GIFT_IDS)
os.makedirs("src/Krynn.Core/Spells", exist_ok=True)
open("src/Krynn.Core/Spells/KrynnSpells.cs", "w").write(f"""using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Spells;

/// <summary>
/// The spells only the Krynn games have: the free spells a cleric's deity gives (spell numbers 101 to 107,
/// cast class 2). Their numbers sit inside the shared spell list, which leaves them free.
/// </summary>
/// <remarks>Generated by tools/generate_unified_ids.py; see docs/krynn/dkk/unified-ids.md.</remarks>
public static class KrynnSpells
{{
{gift_lines}

    /// <summary>Every Krynn-only spell, in number order.</summary>
    public static readonly IReadOnlyList<SpellKind> All = [{gift_all}];

    /// <summary>The name of a Krynn-only spell, or null for any other spell.</summary>
    public static string? NameOf(SpellKind kind) => kind switch
    {{
{chr(10).join(f'        {spells[n]} => nameof({spells[n]}),' for n in KRYNN_GIFT_IDS)}
        _ => null,
    }};
}}
""")


def table(name, kind, mapping):
    rows = ", ".join(f"({c}, {u})" for c, u in sorted(mapping.items()))
    return (name, kind, rows)


cs = ["namespace ChampionsOfKrynn.Core.Magic;", "", "using ModernGoldBox.Core.Magic;", ""]
cs = ["using ModernGoldBox.Core.Magic;", "", "namespace ChampionsOfKrynn.Core.Magic;", "",
      "/// <summary>",
      "/// Champions of Krynn's spell and effect numbers as the shared lists number them",
      "/// (docs/krynn/dkk/unified-ids.md). Generated by tools/generate_unified_ids.py.",
      "/// </summary>", "public static class ChampionsMagicIds", "{",
      "    private static readonly byte[] Effects = Build(" + str([cok_effect_map.get(n, 0) for n in range(0, 121)]).replace("[", "[").replace("]", "") + ");" if False else ""]
# simple arrays indexed by CoK number
max_effect = max(cok_effect_map)
max_spell = max(cok_spell_map)
effect_array = ", ".join(str(cok_effect_map.get(n, 0)) for n in range(max_effect + 1))
spell_array = ", ".join(str(cok_spell_map.get(n, 0)) for n in range(max_spell + 1))
cs = f'''using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// Champions of Krynn's spell and effect numbers as the shared lists number them
/// (docs/krynn/dkk/unified-ids.md). Generated by tools/generate_unified_ids.py.
/// </summary>
public static class ChampionsMagicIds
{{
    // Indexed by Champions of Krynn's number; 0 is a number the game does not use.
    private static readonly byte[] EffectKinds = [{effect_array}];

    private static readonly byte[] SpellKinds = [{spell_array}];

    public static EffectKind ToEffectKind(byte number) =>
        number < EffectKinds.Length ? (EffectKind)EffectKinds[number] : EffectKind.None;

    public static SpellKind ToSpellKind(byte number) =>
        number < SpellKinds.Length ? (SpellKind)SpellKinds[number] : SpellKind.None;

    /// <summary>The number Champions of Krynn gives an effect, or null when it does not have it.</summary>
    public static byte? EffectNumber(EffectKind kind) => NumberOf(EffectKinds, (byte)kind);

    /// <summary>The number Champions of Krynn gives a spell, or null when it does not have it.</summary>
    public static byte? SpellNumber(SpellKind kind) => NumberOf(SpellKinds, (byte)kind);

    private static byte? NumberOf(byte[] table, byte kind)
    {{
        var index = Array.IndexOf(table, kind, 1);
        return kind == 0 || index < 0 ? null : (byte)index;
    }}
}}
'''
open("src/ChampionsOfKrynn.Core/Magic/ChampionsMagicIds.cs", "w").write(cs)
print(len(effects), len(spells), max_effect, max_spell)
