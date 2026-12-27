using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Moons;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// What CoK's effect handlers ask of the fight they run in, beyond the effect host and the messages: the arena effects only CoK has
/// and what the source keeps in globals. <see cref="Shared.ChampionsFight"/> answers it.
/// </summary>
internal interface IChampionsFight
{
    /// <summary>False for the camp clock, which ends effects with no fight on.</summary>
    bool InCombat { get; }

    IRobeMoonSource? RobeMoon { get; }

    /// <summary>GDVars.gAttackRoll.</summary>
    int EffectAttackRoll { get; set; }

    /// <summary>The round under way, from 1.</summary>
    int Round { get; }

    /// <summary>The creature's readied primary weapon, equipped[0].</summary>
    Item? ReadiedWeapon(CombatantState creature);

    /// <summary>There are item records, so the readied slots are known.</summary>
    bool HasItemData { get; }

    /// <summary>The readied weapon shoots or is thrown, so its wielder is not disarmed.</summary>
    bool ShootsFromAfar(CombatantState creature);

    /// <summary>effhndlr.pas:1471-1501: the weapon stuck in the stone is kept for the treasure.</summary>
    void BankDisarmedWeapon(CharacterId ownerId, Item item);

    /// <summary>The attacker's statistics and weapon after it lost its weapon.</summary>
    void RefreshDisarmed(CombatantState combatant);

    bool IsExplosionBusy { get; }

    void QueueDownedExplosion(CombatantState combatant);

    void ProcessExplosionQueue();

    /// <summary>effhndlr.pas EffCreateAcidPool (1518-1577) for a creature that went down.</summary>
    void DissolveIntoAcid(CombatantState creature, IRandom random);

    bool DrainAcidPool(CharacterId owner, byte instanceId);

    /// <summary>effhndlr.pas EffGateInDeadAllies (1646-1724).</summary>
    void GateInDeadAllies(CombatantState creature, Action<CombatantState> revived, Action spent);

    bool TryRestoreToArena(CombatantState combatant, bool moving);

    /// <summary>effhndlr.pas:1590-1594: the flight of a reflected spell back to its caster.</summary>
    void ShowReflection(CombatantState reflecting, CombatantState caster);
}
