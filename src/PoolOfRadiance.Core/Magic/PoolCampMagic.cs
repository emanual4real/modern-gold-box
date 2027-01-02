using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Magic;

/// <summary>
/// The spells and effects over the party outside a fight, on the same <see cref="PoolSpellCaster"/> and effect engine the
/// fights use. There is no arena: a creature has no neighbours and no target.
/// </summary>
public sealed class PoolCampMagic : IPoolEffectHost, IPoolSpellHost, ICombatMessages<PoolCreature>
{
    private readonly IReadOnlyList<PoolCharacter> party;
    private readonly BaseItemTable items;
    private readonly IRandom random;
    private readonly PoolEffectEngine effects;
    private readonly PoolSpellCaster caster;
    private List<(PoolCharacter Who, string Text)> messages = [];

    public PoolCampMagic(IReadOnlyList<PoolCharacter> party, BaseItemTable items, IRandom random)
    {
        this.party = party;
        this.items = items;
        this.random = random;
        effects = new(this, random) { Messages = this };
        caster = new(effects, this);
    }

    /// <summary>
    /// OVL22.PAS:CastChosenSpell outside a fight, once its targets are chosen: the spell is spent, the caster's
    /// invisibility ends and the handler runs. Gives the messages it made, in order.
    /// </summary>
    /// <param name="number">Pool of Radiance's number of the spell.</param>
    /// <param name="fromItem">The spell is an item's or a scroll's: nothing is forgotten, and the caller spends the item.</param>
    public IReadOnlyList<(PoolCharacter Who, string Text)> Cast(
        int casterIndex, byte number, IReadOnlyList<int> targets, bool fromItem = false)
    {
        ArgumentNullException.ThrowIfNull(targets);
        messages = [];
        var creatures = Creatures;
        var self = creatures[casterIndex];
        effects.State.CurrentCreature = self;
        effects.State.UsingItem = fromItem;
        effects.State.SpellTargets.Clear();
        foreach (var target in targets)
        {
            effects.State.SpellTargets.Add(creatures[target]);
        }

        var spell = PoolSpellCaster.Spell(number);
        caster.CastSpell(
            spell, false, false, () => targets.Count > 0, () => false,
            () => PoolEffectRules.ForgetSpell(self.Member, spell), () => false);
        effects.State.UsingItem = false;
        return messages;
    }

    /// <summary>"Lose it?" was answered Yes for a combat-only spell.</summary>
    public void Lose(int casterIndex, byte number) =>
        PoolEffectRules.ForgetSpell(party[casterIndex], PoolSpellCaster.Spell(number));

    /// <summary>An item was readied, or put away: its effect starts or ends.</summary>
    public IReadOnlyList<(PoolCharacter Who, string Text)> ItemReadied(int memberIndex, Item item, bool putAway)
    {
        messages = [];
        var creature = Creatures[memberIndex];
        effects.ItemReadied(creature, item, putAway);
        RecalcStats(creature);
        return messages;
    }

    /// <summary>Takes one of a member's effects away, running its on-remove handler.</summary>
    public void EndEffect(int memberIndex, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        messages = [];
        var creature = Creatures[memberIndex];
        effects.RemoveEffect(creature, effect.Id, effect);
        RecalcStats(creature);
    }

    /// <summary>
    /// The minutes pass for the party; an effect that runs out ends as it does in a fight.</summary>
    public IReadOnlyList<(PoolCharacter Who, string Text)> PassMinutes(int minutes)
    {
        messages = [];
        foreach (var creature in Creatures)
        {
            PoolRest.Age(creature.Member, minutes, node => effects.RemoveEffect(creature, node.Id, node));
        }

        return messages;
    }

    // The party as it stands: members join and leave between casts.
    public IReadOnlyList<PoolCreature> Creatures =>
        [.. party.Select(member => new PoolCreature(member) { Side = CombatSide.Player })];

    void ICombatMessages<PoolCreature>.CreatureMessage(PoolCreature creature, string text, bool pause) =>
        messages.Add((creature.Member, text));

    public void NameAnimation(PoolCreature creature, bool effect, string text) => messages.Add((creature.Member, text));

    // The "Spell:" line is the fight's.
    public void SpellLine(string text)
    {
    }

    // What the spells ask.

    // Only the fight's spells, which cannot be cast here, ask for the arena.
    public ICombatField<PoolCreature> Field => throw new InvalidOperationException("There is no arena in camp.");

    public byte TrackCloud(PoolCreature owner, SpellCloud<PoolCreature> cloud, byte level) =>
        throw new InvalidOperationException("There is no arena in camp.");

    public bool AttackRoll(PoolCreature attacker, PoolCreature defender) => false;

    public bool IsNextToEnemy(PoolCreature creature) => false;

    // Outside a fight every place is free.
    public bool Place(PoolCreature creature) => true;

    // What the effects ask.

    public bool InCombat => false;

    public int RoundNumber => 0;

    public IEnumerable<PoolCreature> Party => Creatures;

    public byte CasterLevel(byte spell) => PoolEffectRules.CasterLevel(effects, spell);

    public bool InRange(PoolCreature carrier, byte range, PoolCreature creature) => true;

    public IReadOnlyList<PoolCreature> BuildTargetList(PoolCreature seeker, byte range) => [seeker];

    public void RemoveSpell(PoolCreature creature, byte spell) => PoolEffectRules.ForgetSpell(creature.Member, spell);

    public void EndActions(PoolCreature creature)
    {
    }

    public void InflictDamage(PoolCreature creature, byte damage)
    {
        var result = HitPointDamage.Apply(creature.Member.CurrentHitPoints, damage, creature.Member.Status);
        creature.Member.Status = result.Status;
        creature.Member.CurrentHitPoints = (byte)result.HitPoints;
    }

    public void CreatureDowned(PoolCreature creature)
    {
    }

    public void RecalcStats(PoolCreature creature) => PoolCombatValues.Recalculate(creature.Member, items);

    public byte WeaponPlus(PoolCreature creature) => unchecked((byte)(ReadiedWeapon(creature)?.Plus ?? 0));

    public DamagingWeaponInfo? FindDamagingWeapon(PoolCreature creature) => null;

    public Item? ReadiedWeapon(PoolCreature creature) => PoolInventory.Slots(creature.Member, items)[0];

    public Item? AttackItem(PoolCreature creature) => ReadiedWeapon(creature);

    /// <summary>A member's saving throw outside a fight, with the effects on them.</summary>
    public bool Saves(int memberIndex, int kind, sbyte modifier) =>
        RollSavingThrow(Creatures[memberIndex], unchecked((byte)kind), unchecked((byte)modifier));

    /// <summary>A script's attack roll against a member (OVL24.PAS:389-402), with the effects on them.</summary>
    public bool Hits(int memberIndex, byte level)
    {
        var creature = Creatures[memberIndex];
        return PoolDamageRules.Hits(creature.Member, level, random, roll =>
        {
            effects.CurrentAttackRoll = roll;
            effects.Trigger(EffectCondition.AttackRollDefender, creature);
            return effects.CurrentAttackRoll;
        });
    }

    public bool RollSavingThrow(PoolCreature creature, byte saveType, byte modifier) =>
        PoolEffectRules.RollSavingThrow(effects, random, creature, saveType, modifier);

    public byte Distance(PoolCreature creature, PoolCreature? target) => byte.MaxValue;

    public void ShowImmolation(PoolCreature creature)
    {
    }

    public EffectSpellInfo? Spell(byte spell) => null;

    public bool HasSpiritualHammer(PoolCreature creature) => PoolEffectRules.HasSpiritualHammer(creature.Member);

    public void RemoveSpiritualHammer(PoolCreature creature) => PoolEffectRules.RemoveSpiritualHammer(creature.Member);

    public bool GiveSpiritualHammer(PoolCreature creature) => PoolEffectRules.GiveSpiritualHammer(creature.Member);

    public byte IndexOf(PoolCreature creature) =>
        (byte)Math.Max(0, party.ToList().IndexOf(creature.Member));

    public PoolCreature? CreatureAt(byte index) => index < party.Count ? Creatures[index] : null;

    public int SideCount(int side) => Creatures.Count(c => (int)c.Side == side && c.InPlay);

    public bool Revive(PoolCreature creature, byte hitPoints)
    {
        creature.Member.Status = CreatureStatus.Okay;
        creature.Member.CurrentHitPoints = hitPoints;
        return true;
    }

    public void Leave(PoolCreature creature)
    {
    }

    public bool CanGazeAt(PoolCreature creature, PoolCreature target) => false;

    public void ShowRay(PoolCreature from, PoolCreature to, bool acid)
    {
    }

    // There is no fight to attack in.
    public int FirstFormHits => 0;

    public void AttackWithForm(
        PoolCreature attacker, PoolCreature target, int form, byte rolls, byte sides, byte attacks, bool fromBehind)
    {
    }

    public void ClearCloud(PoolCreature owner, byte data)
    {
    }
}
