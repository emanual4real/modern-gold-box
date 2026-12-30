using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace PoolOfRadiance.Core.Characters;

/// <summary>Saving throws, attacks with no attacker and damage, as a script deals them.</summary>
public static class PoolDamageRules
{
    private const int NaturalOne = 1, NaturalTwenty = 20, TwentyCounts = 100;

    /// <summary>OVL24.PAS:430-448, SavingThrow: a 1 fails, a 20 saves, else the d20 and bonuses reach the save.</summary>
    // The effects that change a save (hook $C) are added by PoolEffectRules around this.
    // SOURCE DEFECT (C# requirement): OVL03.PAS:1789 asks for kinds 5 to 7 past the five saves; no save is made.
    public static bool Saves(PoolCharacter member, int kind, sbyte modifier, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(random);
        var roll = random.Next(1, 20);
        return roll switch
        {
            NaturalOne => false,
            NaturalTwenty => true,
            _ => kind >= 0 && kind < member.SavingThrows.Length &&
                roll + member.Combat.SaveBonus + modifier >= member.SavingThrows[kind],
        };
    }

    /// <summary>OVL24.PAS:389-402, RollBeatsResistance: the d20 and level pass the armor class; a 1 misses.</summary>
    /// <param name="changed">The target's effects (hook $10) on the d20; a result below 0 misses.</param>
    public static bool Hits(PoolCharacter member, byte level, IRandom random, Func<int, int>? changed = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(random);
        var roll = random.Next(1, 20);
        if (roll == NaturalOne)
        {
            return false;
        }
        var attack = roll == NaturalTwenty ? TwentyCounts : roll;
        attack = changed?.Invoke(attack) ?? attack;
        return attack >= 0 && attack + level > member.Combat.ArmorClass;
    }

    /// <summary>RES12.PAS:1374-1420, ApplyDamage: the shared rule of the Krynn games.</summary>
    public static void Hurt(PoolCharacter member, byte damage)
    {
        ArgumentNullException.ThrowIfNull(member);
        var after = HitPointDamage.Apply(member.CurrentHitPoints, damage, member.Status);
        member.Status = after.Status;
        member.CurrentHitPoints = (byte)after.HitPoints;
    }

    /// <summary>OVL24.PAS:739-760, HealCharacter: the shared rule; a dead member gets nothing.</summary>
    public static bool Heal(PoolCharacter member, int amount) =>
        HitPointRestoration.Restore(member, (byte)Math.Min(amount, byte.MaxValue), onlyWhenHurt: true, inCombat: false);
}
