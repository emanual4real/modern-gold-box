using Krynn.Core.SavingThrows;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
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
    IReadOnlyList<ResolveSpellApplication>? SideApplications = null,
    CombatStinkingCloudNode? StinkingCloud = null,
    IReadOnlyList<CombatTerrainEffectResult>? TerrainEffects = null)
{
    /// <summary>
    /// The cast's steps in source order, from the spell's flight through
    /// each target's damage, "lost a spell", "Goes Down", CreatureDowned
    /// and effect messages ("is Unaffected", "is Cured" and the effect's
    /// own text). Steps still described by <see
    /// cref="Magic.SpellPresentationEvent"/> are carried as <see
    /// cref="CombatSpellPresentationEvent"/>; presentation reads this list
    /// instead of <see cref="PresentationEvents"/>.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
