using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// Casting in a fight (OVL13.PAS, FindSpellTarget, SelectSpellTargets and CastCombatSpell; OVL09.PAS, SpellAccepted and
/// CastMemorizedSpell) on the shared <see cref="CombatSpellActions{TCreature}"/>.
/// </summary>
internal sealed class PoolCombatSpells : CombatSpellActions<PoolCreature>
{
    private const int AimTries = 20;
    private const byte CureLightWounds = 3;

    // POOLVARS.PAS, HelplessAffects.
    private static readonly byte[] HelplessEffects = [0x1F, 0x33, 0x34, 0x35];

    private readonly PoolFightServices fight;
    private readonly IRandom random;

    public PoolCombatSpells(PoolFightServices fight, PoolSpellCaster caster, ISpellShapes shapes, IRandom random)
        : base(fight.Effects, caster, shapes)
    {
        this.fight = fight;
        this.random = random;
        CureTarget = FindNearbyTarget;
    }

    // Unimplemented: Stinking Cloud, Lightning Bolt and the monsters' beam, which are not offered.
    public static bool Castable(byte spell)
    {
        var number = PoolSpellCaster.Number(spell);
        return number is not (34 or 51 or 60) && PoolSpellTable.Row(number).UsedIn != 0;
    }

    /// <summary>OVL22.PAS:342-362, SpellAreaSize: how far the spell reaches from the current caster.</summary>
    public byte Reach(byte spell)
    {
        var row = Row(spell);
        var reach = unchecked((byte)(row.Range + row.RangePerLevel * fight.Effects.Host.CasterLevel(spell)));
        return reach switch
        {
            0 when row.Targeting != 0 => 1,
            byte.MaxValue => 1,
            _ => reach,
        };
    }

    public static byte Priority(byte spell) => Row(spell).Priority;

    protected override IEnumerable<PoolCreature> AllCreatures => fight.Fight.Creatures;

    // SOURCE DEFECT: OVL13.PAS, SelectSpellTargets: the area of an aim-or-area spell is "(x and $F) shr 4", always 0.
    protected override byte Targeting(byte spell)
    {
        var targeting = Row(spell).Targeting;
        return (targeting & 0x0F) == 0x0F ? (byte)0x0F : targeting;
    }

    protected override bool UsableInCombat(byte spell) => Castable(spell);

    protected override byte CastingTime(byte spell) => Row(spell).CastingTime;

    // Hold Person may be aimed at the caster here.
    protected override bool RefusesSelf(byte spell) => false;

    protected override void SpendSpell(PoolCreature creature, byte spell) => fight.RemoveSpell(creature, spell);

    protected override void NoteAllyAttacked() => fight.NoteAllyAttacked();

    // OVL13.PAS, FindSpellTarget, under the computer.
    protected override PoolCreature? PickSpellTarget(PoolCreature creature, byte spell)
    {
        var row = Row(spell);
        if (row.Offensive == 0)
        {
            if (PoolSpellCaster.Number(spell) == CureLightWounds && FindNearbyTarget(creature) is null)
            {
                return null;
            }

            creature.Target = creature;
            return creature;
        }

        var reach = Reach(spell);
        for (var tries = 0; tries < AimTries; tries++)
        {
            if (!fight.AcquireTarget(creature, reach, false, true, false) || creature.Target is not PoolCreature target)
            {
                continue;
            }

            if (row.FriendlyRadius > 0 && HasFriendNear(creature, target, row.FriendlyRadius))
            {
                continue;
            }

            // A spell that only holds is not wasted on the helpless.
            if (PoolFightServices.IsHeld(target) && HelplessEffects.Contains(row.Effect))
            {
                continue;
            }

            return target;
        }

        return null;
    }

    protected override (int X, int Y)? AimArea(PoolCreature creature, byte spell) =>
        PickSpellTarget(creature, spell) is { } target ? (target.X, target.Y) : null;

    /// <summary>OVL09.PAS, CastMemorizedSpell: up to seven rounds of three random picks, asking less each round.</summary>
    public byte PickSpell(PoolCreature creature)
    {
        var held = Memorized(creature);
        var rounds = random.Next(1, 7);
        if (held.Count == 0 || creature.Member.Npc <= 0x7F || fight.EnemyTeamCount(creature) == 0)
        {
            return 0;
        }

        fight.Effects.State.CurrentCreature = creature;
        for (var (round, priority) = (1, 7); round <= rounds; round++, priority--)
        {
            for (var pick = 0; pick < 3; pick++)
            {
                var spell = held[random.Next(1, held.Count) - 1];
                if (Accepted(creature, spell, priority))
                {
                    return spell;
                }
            }
        }

        return 0;
    }

    /// <summary>The memorized spells ready to cast, by their shared numbers, a copy each.</summary>
    public static IReadOnlyList<byte> Memorized(PoolCreature creature) =>
        [.. creature.Member.MemorizedSpells.Where(held => held.Spell > 0 && !held.Pending)
            .Select(held => PoolSpellCaster.Spell(held.Spell))];

    // OVL09.PAS:150-203, SpellAccepted.
    private bool Accepted(PoolCreature creature, byte spell, int priority)
    {
        var row = Row(spell);
        if (!Castable(spell) || row.Priority < priority)
        {
            return false;
        }

        var cure = PoolSpellCaster.Number(spell) == CureLightWounds;
        if (cure ? FindNearbyTarget(creature) is not null : row.Offensive == 0)
        {
            return true;
        }

        var enemies = fight.EnemiesWithin(creature, Reach(spell));
        return enemies.Count > 0 &&
            (row.FriendlyRadius == 0 || !enemies.Any(enemy => HasFriendNear(creature, enemy, row.FriendlyRadius)));
    }

    private bool HasFriendNear(PoolCreature caster, PoolCreature around, byte radius) =>
        fight.CreaturesNear(around.X, around.Y, radius).Any(creature => creature.Side == caster.Side);

    // OVL13.PAS, FindNearbyTarget: the most hurt of its side beside it, itself under half; else a companion lying there.
    private PoolCreature? FindNearbyTarget(PoolCreature creature)
    {
        PoolCreature? chosen = null;
        PoolCreature? body = null;
        var lowest = byte.MaxValue + 0;
        foreach (var (dx, dy) in Around)
        {
            var (x, y) = (creature.X + dx, creature.Y + dy);
            var (slot, terrain) = fight.Fight.Map.GetArenaContents(x, y);
            if (slot > 0)
            {
                var other = fight.Fight.Creatures[slot - 1];
                var member = other.Member;
                if (other.Side == creature.Side && member.CurrentHitPoints < member.MaximumHitPoints &&
                    (member.CurrentHitPoints < lowest ||
                        (other == creature && member.CurrentHitPoints < member.MaximumHitPoints / 2)))
                {
                    (chosen, lowest) = (other, member.CurrentHitPoints);
                }
            }
            else if (terrain == fight.Fight.Arena.Policy.SpecialTerrains.Corpse)
            {
                body = fight.Fight.Downed.FirstOrDefault(
                    downed => downed.X == x && downed.Y == y && downed.Creature?.Member.Status is
                        ModernGoldBox.Core.Characters.CreatureStatus.Unconscious or
                        ModernGoldBox.Core.Characters.CreatureStatus.Dying)?.Creature ?? body;
            }
        }

        return lowest < 8 || body is null ? chosen : body;
    }

    private static readonly (int X, int Y)[] Around =
        [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, 0)];

    private static PoolSpellRow Row(byte spell) => PoolSpellTable.Row(PoolSpellCaster.Number(spell));
}
