using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Characters;

/// <summary>The fields a fight reads, which a monster's record sets (POOLVARS.PAS, TCharacter).</summary>
public sealed partial class PoolCharacter : ICombatCharacter, IHealable
{
    // OVL16.PAS:843-845: a created character hits bare-handed for one die of two sides and takes Strength bonuses.

    /// <summary>+$A3: the dice rolled for damage without a weapon.</summary>
    public byte BaseDamageRolls { get; set; } = 1;

    /// <summary>+$A7: added to that damage.</summary>
    public sbyte BaseDamageModifier { get; set; }

    /// <summary>+$AA: Strength changes to hit and damage.</summary>
    public bool UsesStrength { get; set; } = true;

    /// <summary>+$A2, +$A4, +$A6 and +$A8: a monster's second attack form, its rate in half attacks as
    /// <see cref="Attacks"/>.</summary>
    public byte SecondaryAttacks { get; set; }

    public byte SecondaryDamageRolls { get; set; }

    public byte SecondaryDamageSides { get; set; }

    public sbyte SecondaryDamageModifier { get; set; }

    /// <summary>+$9F: the kind of creature some spells look for; 0 for a character.</summary>
    public byte CreatureType { get; set; }

    /// <summary>+$76: a monster's row of the turning table; 0 for the living.</summary>
    public sbyte UndeadRank { get; set; }

    /// <summary>+$10E: 0 the party's side.</summary>
    public byte Side { get; set; }

    /// <summary>+$B8: the experience a defeated monster is worth, before its hit points.</summary>
    public ushort ExperienceValue { get; set; }

    /// <summary>+$BA: the experience for each hit point rolled.</summary>
    public byte ExperiencePerHitPoint { get; set; }

    /// <summary>+$10C: the health status.</summary>
    public CreatureStatus Status { get; set; }

    /// <summary>+$10D: the character can act. The status holds it.</summary>
    bool ICombatCharacter.InPlay => Status == CreatureStatus.Okay;

    bool IHealable.InPlay
    {
        get => Status is CreatureStatus.Okay or CreatureStatus.Animated;
        set { }
    }

    byte IHealable.HitPoints
    {
        get => CurrentHitPoints;
        set => CurrentHitPoints = value;
    }

    int ICombatCharacter.CurrentHitPoints => CurrentHitPoints;

    int ICombatCharacter.MaximumHitPoints => MaximumHitPoints;

    byte ICombatCharacter.Dexterity => Score(Ability.Dexterity);

    byte ICombatCharacter.SecondaryAttackRate => SecondaryAttacks;

    // RES12.PAS:758-762: a fighter who is not a monster sweeps by level.
    byte ICombatCharacter.AttackLevel =>
        Race != Race.Monster && Level(CharacterClass.Fighter) > 0 ? Level(CharacterClass.Fighter) : (byte)1;

    byte ICombatCharacter.IconDimensions => CombatSize;
}
