using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSpellProfile(
    SpellId Spell,
    byte CastTime,
    byte Range,
    bool CombatAllowed = true,
    CombatSpellEffectKind EffectKind = CombatSpellEffectKind.None,
    byte DiceCount = 0,
    byte DiceSides = 0,
    sbyte Modifier = 0,
    EffectId? Effect = null,
    ushort EffectDuration = 0,
    byte EffectStrength = 0,
    byte OnRemove = 0,
    int? SaveType = null,
    bool SaveNegates = false,
    DamageElement Element = DamageElement.None,
    byte Area = 0,
    byte ElementMask = 0,
    string? EffectMessage = null,
    CombatSpellDamageMode DamageMode =
        CombatSpellDamageMode.Fixed,
    CombatSpellTargetMode TargetMode =
        CombatSpellTargetMode.Single,
    bool DeityBonus = false,
    bool AnnounceHealStatus = false,
    CombatSpellStrengthMode StrengthMode =
        CombatSpellStrengthMode.CasterLevel,
    bool GrantsSpiritualHammer = false,
    // An effect the caster gets before the spell is resolved on its targets, for the spell's duration.
    ModernGoldBox.Core.Magic.EffectKind? CasterEffect = null,
    bool EmptySourceHandler = false,
    bool TeleportsCaster = false,
    CombatSpellTargetFilter TargetFilter =
        CombatSpellTargetFilter.None,
    CombatSpellSaveModifier SaveModifier =
        CombatSpellSaveModifier.None,
    bool RunsCharmHandler = false)
{
    public int InitiativeDelay => CastTime / 3;
}
