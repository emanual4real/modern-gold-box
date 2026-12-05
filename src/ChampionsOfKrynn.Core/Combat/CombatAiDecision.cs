using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiDecision(
    CombatAiIntent Intent,
    CharacterId? Target = null,
    SpellId? Spell = null,
    Item? Item = null);
