using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAttackResult(
    bool Hit,
    int AttackRoll,
    int DamageRolled,
    int DamageApplied,
    CreatureStatus DefenderStatus,
    byte Overkill,
    int AttacksAttempted = 1,
    int Hits = 0,
    bool Backstab = false,
    IReadOnlyList<EffectId>? EffectsRemoved = null,
    SpellId? SpellInterrupted = null,
    bool WeaponDisarmed = false,
    ItemId? DisarmedItemId = null,
    bool TargetParalyzed = false,
    int MissilesAvoided = 0)
{
    /// <summary>
    /// The swings made in attack phase 1 (cbtacts.pas RollAttacks
    /// attacksMade[1]); MakeAttack spends a fired or thrown item by this
    /// count alone (line 926).
    /// </summary>
    public int PhaseOneAttacksAttempted { get; init; }

    /// <summary>
    /// The attack's observable steps in source order (sounds, attack and
    /// miss lines, lost spells, going down, CreatureDowned).
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
