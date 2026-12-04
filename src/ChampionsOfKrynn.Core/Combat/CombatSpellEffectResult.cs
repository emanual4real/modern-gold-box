using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSpellEffectResult(
    CombatSpellCastOutcome Cast,
    SavingThrowResult? SavingThrow,
    int AmountRolled,
    int AmountApplied,
    EffectId? EffectApplied,
    bool MinorGlobeNullified = false,
    CharacterId? ReflectedTarget = null,
    CombatSpellCastOutcome? ReflectedCast = null,
    IReadOnlyList<CharacterId>? DragonFearAffectedCharacterIds = null,
    IReadOnlyList<CharacterId>? FrightenedCharacterIds = null,
    bool BerserkApplied = false,
    bool DispelMagicTriggered = false,
    IReadOnlyList<EffectId>? DispelledEffectIds = null,
    IReadOnlyList<CharacterId>? GatedInCharacterIds = null,
    IReadOnlyList<CharacterId>? StenchAffectedCharacterIds = null,
    IReadOnlyDictionary<CharacterId, int>? ImmolateDamage = null,
    CharacterId? ZapNearbyTarget = null,
    int ZapNearbyDamage = 0,
    CombatPosition? AcidPoolPosition = null,
    byte? AcidPoolDuration = null,
    IReadOnlyList<SpellPresentationEvent>? PresentationEvents = null,
    IReadOnlyList<ResolveSpellApplication>? SideApplications = null);
