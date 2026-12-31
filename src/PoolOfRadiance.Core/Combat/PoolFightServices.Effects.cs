using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The fight as the effects see it.</summary>
internal sealed partial class PoolFightServices : IPoolEffectHost
{
    private readonly PoolEffectEngine effects;

    public PoolEffectEngine Effects => effects;

    bool IPoolEffectHost.InCombat => fight.InCombat;

    int IPoolEffectHost.RoundNumber => fight.RoundNumber;

    public IEnumerable<PoolCreature> Party => fight.Creatures;

    public TargetFinder<PoolCreature> EffectTargets => targets;

    public IReadOnlyList<PoolCreature> BuildTargetList(PoolCreature seeker, byte range) =>
        [.. targets.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    public bool InRange(PoolCreature carrier, byte range, PoolCreature creature) =>
        BuildTargetList(carrier, range).Contains(creature);

    public byte CasterLevel(byte spell) => PoolEffectRules.CasterLevel(effects, spell);

    public void RemoveSpell(PoolCreature creature, byte spell) => PoolEffectRules.ForgetSpell(creature.Member, spell);

    public void EndActions(PoolCreature creature) => CombatAi<PoolCreature>.EndActions(creature);

    // OVL13.PAS:291-297 and OVL24.PAS:677-682: a caster who is hurt loses the spell and keeps the turn to come.
    public void EndTurnOfHurtCaster(PoolCreature creature) => creature.SpellCast = 0;

    public void SpellLost(PoolCreature defender) => ((ICombatMessages<PoolCreature>)Cues).SpellLost(defender, "lost a spell");

    public void InflictDamage(PoolCreature creature, byte damage) => attacks.InflictDamage(creature, damage);

    public byte WeaponPlus(PoolCreature creature) =>
        unchecked((byte)(((IPoolEffectHost)this).ReadiedWeapon(creature)?.Plus ?? 0));

    public DamagingWeaponInfo? FindDamagingWeapon(PoolCreature creature) =>
        ((IPoolEffectHost)this).AttackItem(creature) is { } item
            ? new(item.Plus, items[item.Type].WeaponClass)
            : null;

    Item? IPoolEffectHost.ReadiedWeapon(PoolCreature creature) => Slots(creature)[0];

    Item? IPoolEffectHost.AttackItem(PoolCreature creature)
    {
        var slots = Slots(creature);
        return RangedWeaponRules.FindDamagingRangedWeapon(slots, items, out var shot) && shot is not null
            ? shot
            : slots[0];
    }

    public bool RollSavingThrow(PoolCreature creature, byte saveType, byte modifier) =>
        PoolEffectRules.RollSavingThrow(effects, random, creature, saveType, modifier);

    public void ShowImmolation(PoolCreature creature)
    {
    }

    // No shared handler of a Pool of Radiance effect asks for a spell's row.
    public EffectSpellInfo? Spell(byte spell) => null;

    public bool HasSpiritualHammer(PoolCreature creature) => PoolEffectRules.HasSpiritualHammer(creature.Member);

    public void RemoveSpiritualHammer(PoolCreature creature) => PoolEffectRules.RemoveSpiritualHammer(creature.Member);

    public bool GiveSpiritualHammer(PoolCreature creature) => PoolEffectRules.GiveSpiritualHammer(creature.Member);

    public byte IndexOf(PoolCreature creature) => (byte)Math.Max(0, IndexIn(fight.Creatures, creature));

    private static int IndexIn(IReadOnlyList<PoolCreature> creatures, PoolCreature creature)
    {
        for (var index = 0; index < creatures.Count; index++)
        {
            if (ReferenceEquals(creatures[index], creature))
            {
                return index;
            }
        }

        return -1;
    }

    public PoolCreature? CreatureAt(byte index) => index < fight.Creatures.Count ? fight.Creatures[index] : null;

    public int SideCount(int side) => fight.Creatures.Count(c => (int)c.Side == side && c.InPlay);

    // OVL24.PAS:765-790, ReviveCombatant.
    public bool Revive(PoolCreature creature, byte hitPoints)
    {
        if (!fight.Map.IsValidCreatureLoc(creature, creature.X, creature.Y, true))
        {
            return false;
        }

        creature.Member.Status = CreatureStatus.Okay;
        creature.Member.CurrentHitPoints = hitPoints;
        Cues.CreatureMessage(
            creature, creature.Side == CombatSide.Enemy ? "stands up and grins" : "gets back up", true);
        return true;
    }

    public void Leave(PoolCreature creature)
    {
        creature.IconSize = 0;
        EndActions(creature);
    }

    public int FirstFormHits { get; private set; }

    public void AttackWithForm(
        PoolCreature attacker, PoolCreature target, int form, byte rolls, byte sides, byte count, bool fromBehind)
    {
        var member = attacker.Member;
        var held = form == 1
            ? (member.Combat.DamageRolls, member.Combat.DamageSides)
            : (member.SecondaryDamageRolls, member.SecondaryDamageSides);
        Arm(member, form, rolls, sides);
        (attacker.AttacksLeft1, attacker.AttacksLeft2) = form == 1 ? (count, (byte)0) : ((byte)0, count);
        attacker.AttackForm = (byte)form;
        attacks.MakeAttack(attacker, target, fromBehind, null);
        Arm(member, form, held.Item1, held.Item2);
        (attacker.AttacksLeft1, attacker.AttacksLeft2) = (0, 0);
        EndActions(attacker);
    }

    private static void Arm(PoolCharacter member, int form, byte rolls, byte sides)
    {
        if (form == 1)
        {
            (member.Combat.DamageRolls, member.Combat.DamageSides) = (rolls, sides);
        }
        else
        {
            (member.SecondaryDamageRolls, member.SecondaryDamageSides) = (rolls, sides);
        }
    }

    public bool CanGazeAt(PoolCreature creature, PoolCreature target)
    {
        ushort distance = byte.MaxValue;
        return targets.CanTarget(creature, target, false) && movement.WalkLine(creature, target, ref distance);
    }

    // OVL12.PAS:1507-1509 (the gazes) and 2135-2137 (the spit).
    public void ShowRay(PoolCreature from, PoolCreature to, bool acid)
    {
        var (cell, pictures, pace) = acid ? ((byte)23, 1, 30) : ((byte)18, 4, 45);
        Fly(PoolMissile.Ray(cell, pictures, pace, from.X, from.Y, to.X, to.Y));
    }
}
