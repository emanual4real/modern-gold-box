using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The fight as the effects see it.</summary>
internal sealed partial class PoolFightServices : IPoolEffectHost
{
    // RES12.PAS:203-204, the caster levels of a spell from an item and of one of class 2.
    private const byte ItemSpellLevel = 6;
    private const byte SpecialSpellLevel = 12;

    // OVL12.PAS, GiveSpiritualHammer: item type $14 with third name $F3; a character carries 16 items.
    private const byte HammerType = 0x14;
    private const byte HammerNameId = 0xF3;
    private const int ItemLimit = 16;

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

    // RES12.PAS:1550-1559, SpellCasterLevel of the current character.
    public byte CasterLevel(byte spell)
    {
        var number = PoolMagicIds.SpellNumber((SpellKind)spell) ?? 0;
        var spellClass = number < ClassTables.Spells.Count ? ClassTables.Spells[number].Class : 0;
        if (spellClass is not (0 or 1))
        {
            return SpecialSpellLevel;
        }

        if (effects.State.UsingItem)
        {
            return ItemSpellLevel;
        }

        return effects.State.CurrentCreature?.Member.Level(
            spellClass == 0 ? CharacterClass.Cleric : CharacterClass.MagicUser) ?? 0;
    }

    // A spell lost is spent as a cast one is: the slot waits for the next rest.
    // DECIDED (user, 2026-12-29, D1): RES12.PAS:931-945, ForgetSpell clears the slot.
    // SOURCE DEFECT (C# requirement): ForgetSpell takes it from SelectedCharacter, who need not be the one hurt; the port
    // takes it from the caster.
    public void RemoveSpell(PoolCreature creature, byte spell)
    {
        var number = PoolMagicIds.SpellNumber((SpellKind)spell);
        var slots = creature.Member.MemorizedSpells;
        var slot = Array.FindIndex(slots, held => held.Spell == number && !held.Pending);
        if (number is not null && slot >= 0)
        {
            slots[slot] = new(number.Value, true);
        }
    }

    public void EndActions(PoolCreature creature) => CombatAi<PoolCreature>.EndActions(creature);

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

    /// <summary>OVL24.PAS:430-448, SavingThrow, with the save effects.</summary>
    public bool RollSavingThrow(PoolCreature creature, byte saveType, byte modifier)
    {
        var roll = random.Next(1, 20);
        if (roll is 1 or 20)
        {
            return effects.State.CurrentSaveResult = roll == 20;
        }

        var member = creature.Member;
        effects.State.CurrentSaveType = saveType;
        effects.State.CurrentSaveRoll = unchecked((byte)(roll + member.Combat.SaveBonus + (sbyte)modifier));
        effects.Trigger(EffectCondition.SavingThrow, creature);
        return effects.State.CurrentSaveResult = saveType < member.SavingThrows.Length &&
            unchecked((sbyte)effects.State.CurrentSaveRoll) >= member.SavingThrows[saveType];
    }

    public void ShowImmolation(PoolCreature creature)
    {
    }

    // No shared handler of a Pool of Radiance effect asks for a spell's row.
    public EffectSpellInfo? Spell(byte spell) => null;

    public bool HasSpiritualHammer(PoolCreature creature) => creature.Member.Items.Any(IsHammer);

    public void RemoveSpiritualHammer(PoolCreature creature)
    {
        if (creature.Member.Items.FirstOrDefault(IsHammer) is { } hammer)
        {
            creature.Member.Items.Remove(hammer);
        }
    }

    public bool GiveSpiritualHammer(PoolCreature creature)
    {
        if (creature.Member.Items.Count >= ItemLimit)
        {
            return false;
        }

        // Its affects $17 and $89: the spell's effect, and the handler that ends it when the hammer goes.
        creature.Member.Items.Add(
            new("", HammerType, [0, 0x14, HammerNameId], 1, 0, false, 0, false, 0, 1, 0, 0, 0x17, 0x89, null));
        return true;
    }

    private static bool IsHammer(Item item) => item.Type == HammerType && item.NameIds[2] == HammerNameId;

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

    public bool CanGazeAt(PoolCreature creature, PoolCreature target)
    {
        ushort distance = byte.MaxValue;
        return targets.CanTarget(creature, target, false) && movement.WalkLine(creature, target, ref distance);
    }

    // Unimplemented: the lines of the gazes and the acid.
    public void ShowRay(PoolCreature from, PoolCreature to, bool acid)
    {
    }
}
