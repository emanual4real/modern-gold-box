using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What Pool of Radiance's effect handlers ask of the fight, beyond what the shared handlers ask.</summary>
public interface IPoolEffectHost : IGoldBoxEffectHost<PoolCreature>
{
    /// <summary>A fight is on (ViewMode = combat).</summary>
    bool InCombat { get; }

    /// <summary>CombatRound: 0 before the first round.</summary>
    int RoundNumber { get; }

    /// <summary>SlotItems[0]: the weapon in hand, or null.</summary>
    Item? ReadiedWeapon(PoolCreature creature);

    /// <summary>RES12.PAS:1786-1809, ChooseAttackItem, else the weapon in hand: what the creature strikes with.</summary>
    Item? AttackItem(PoolCreature creature);

    /// <summary>The creature's number in the fight (CombatantIndex).</summary>
    byte IndexOf(PoolCreature creature);

    /// <summary>The creature of a number, or null.</summary>
    PoolCreature? CreatureAt(byte index);

    /// <summary>SideCounts: the creatures of a side still in the fight.</summary>
    int SideCount(int side);

    /// <summary>OVL24.PAS:765-790, ReviveCombatant: back on its square with the hit points; false with no room.</summary>
    bool Revive(PoolCreature creature, byte hitPoints);

    /// <summary>OVL24.PAS:502-525, DropCombatant for a creature that leaves alive: off the map with its turn over.</summary>
    void Leave(PoolCreature creature);

    /// <summary>AttackTargetAllowed and WalkLine: the creature may gaze at the target.</summary>
    bool CanGazeAt(PoolCreature creature, PoolCreature target);

    /// <summary>Shows a gaze or a jet of acid from one creature to another.</summary>
    void ShowRay(PoolCreature from, PoolCreature to, bool acid);

    /// <summary>
    /// PerformAttack with one attack form alone (1 or 2), armed with these dice, and the attacker's turn over.
    /// </summary>
    void AttackWithForm(PoolCreature attacker, PoolCreature target, int form, byte rolls, byte sides, byte attacks, bool fromBehind);

    /// <summary>The first form's hits of the attack in hand (AttackSlotRolls[1]).</summary>
    int FirstFormHits { get; }

    /// <summary>The cloud that its caster's effect names ends.</summary>
    void ClearCloud(PoolCreature owner, byte data);
}
