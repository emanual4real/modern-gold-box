using Krynn.Core.SavingThrows;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatTerrainEffectResult(
    CharacterId Character,
    bool EncounteredCloud,
    bool EncounteredAcidPool,
    SavingThrowResult? SavingThrow = null,
    EffectId? EffectApplied = null,
    int DamageRolled = 0,
    int DamageApplied = 0,
    CharacterId? CloudOwner = null,
    CharacterId? EffectRecipient = null);
