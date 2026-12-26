using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Spells;

// magic.pas (DKK line numbers): the damage spells.
// The messages are printed through engine.Messages (audited 2026-12-23). Unimplemented: the scroll of the view to a fireball's cell
// (CbtMap.ScrollView) and the lightning bolt's animation.
public abstract partial class SpellCaster<TCreature>
{
    /// <summary>Everyone in the fight, in the order of the source's creature slots.</summary>
    protected abstract IEnumerable<TCreature> AllCreatures { get; }

    protected const byte EffectAdded = 9;
    protected const byte Elemental = 0x40;
    protected const byte DelayBlastFireball = 108;
    protected const byte FireballSpell = 47;

    /// <summary>
    /// The arena's spell shapes (the cone, the burst and the bolt), which Fireball outside a dungeon, Cone of Cold and Lightning Bolt
    /// use; set it with the fight.
    /// </summary>
    public ISpellShapes? Shapes { get; set; }

    /// <summary>GDVars.zone0^.inDungeon = 1: a fireball takes the targets that were chosen, and a bolt rebounds off walls.</summary>
    public bool InDungeon { get; set; }

    protected void RegisterDamage()
    {
        foreach (var spell in new byte[] { 9, 107 })
        {
            Register(spell, SpellBurningHands);
        }

        foreach (var spell in new byte[] { 47, 64, 108 })
        {
            Register(spell, SpellFireball);
        }

        Register(15, SpellMagicMissile);
        Register(20, SpellShockingGrasp);
        Register(40, SpellHarm);
        Register(51, SpellLightningBolt);
        Register(56, SpellDeathSpell);
        Register(60, SpellDisintegrate);
        Register(65, SpellWandOfMagicMissiles);
        Register(74, SpellFlameStrike);
        Register(76, SpellSlayLiving);
        Register(87, SpellIceStorm);
        Register(92, SpellConeOfCold);
        Register(98, SpellFireTouch);
    }

    protected byte Level => engine.Host.CasterLevel(State.CurrentSpellIndex);

    protected TCreature? CreatureOfSlot(byte slot) => AllCreatures.ElementAtOrDefault(slot - 1);

    /// <summary>magic.pas:SpellBurningHands: fire damage of 1 point per caster level.</summary>
    public void SpellBurningHands() => ResolveSpell(State.CurrentSpellIndex, 0, false, Level, 0x09);

    /// <summary>magic.pas:SpellMagicMissile: (caster level + 1) div 2 missiles of 1d4 + 1 magic damage.</summary>
    public void SpellMagicMissile()
    {
        var value = unchecked((byte)(Level + 1));
        var half = (byte)(value / 2);
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(engine.RollDamageDice(half, 4) + half)), 0x08);
    }

    /// <summary>magic.pas:SpellShockingGrasp: 1d8 plus the caster level in electrical damage.</summary>
    public void SpellShockingGrasp() =>
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(engine.RollDamageDice(1, 8) + Level)), 0x0C);

    /// <summary>magic.pas:SpellFlameStrike: 6d8 fire damage.</summary>
    public void SpellFlameStrike() => ResolveSpell(State.CurrentSpellIndex, 0, false, engine.RollDamageDice(6, 8), 0x09);

    /// <summary>magic.pas:SpellWandOfMagicMissiles: 2d4 + 2.</summary>
    public void SpellWandOfMagicMissiles() =>
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(engine.RollDamageDice(2, 4) + 2)), 0x08);

    /// <summary>magic.pas:SpellIceStorm: 3d10 cold damage.</summary>
    // DECIDED (user, 2026-12-26): cold protection counts against Ice Storm in both games, as CoK's element 10 (magic.pas:2225, CoK)
    // does; DKK passes 8 (magic.pas:2464-2467, DKK), magic damage with no cold.
    public void SpellIceStorm() => ResolveSpell(State.CurrentSpellIndex, 0, false, engine.RollDamageDice(3, 10), 0x0A);

    /// <summary>magic.pas:SpellFireTouch: resolved with no damage.</summary>
    public void SpellFireTouch() => ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0, SpellTexts.CoveredInFlame);

    /// <summary>
    /// magic.pas:SpellFireball: dice of 6 for the caster level (1d3 x 2 + 1 for spell 64), and the same again for Delay Blast Fireball. Outside
    /// a dungeon the targets are everyone within 2 cells of the aimed cell, the caster too.
    /// </summary>
    public void SpellFireball()
    {
        State.AreaSpellActive = 1;
        var value = State.CurrentSpellIndex == 64 ? unchecked((byte)(engine.Roll(1, 3) * 2 + 1)) : Level;
        if (!InDungeon)
        {
            var shapes = Shapes ?? throw new InvalidOperationException("A fireball outside a dungeon needs the arena's shapes.");
            State.SpellTargets.Clear();
            foreach (var slot in shapes.CreaturesNear(State.TargetX, State.TargetY, 2))
            {
                State.SpellTargets.Add(CreatureOfSlot(slot));
            }
        }

        var other = State.CurrentSpellIndex == DelayBlastFireball ? value : (byte)0;
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(engine.RollDamageDice(value, 6) + other)), 0x09);
    }

    /// <summary>
    /// magic.pas:SpellLightningBolt: caster-level d6 along the bolt (saved for half), first on the aimed cell and then on the path away from
    /// the caster for 7 cells, rebounding off dungeon walls.
    /// </summary>
    public void SpellLightningBolt()
    {
        var shapes = Shapes ?? throw new InvalidOperationException("A lightning bolt needs the arena's shapes.");
        var value = engine.RollDamageDice(Level, 6);
        State.ElementMask = 0x0C;
        void Strike(byte slot)
        {
            if (CreatureOfSlot(slot) is { } creature)
            {
                engine.InflictNonWeaponDamage(creature, value, 2, engine.Host.RollSavingThrow(creature, 4, 0));
            }
        }

        byte bounced = 0;
        shapes.LightningAttackAt(State.TargetX, State.TargetY, 0, InDungeon, ref bounced, Strike);
        var targetX = unchecked((byte)State.TargetX);
        var targetY = unchecked((byte)State.TargetY);
        var caster = Caster;
        shapes.LightningPath(
            ref targetX, ref targetY, unchecked((sbyte)caster.X), unchecked((sbyte)caster.Y), 7, 1, InDungeon, Strike, area => State.AreaSpellActive = area);
        State.TargetX = targetX;
        State.TargetY = targetY;
    }

    /// <summary>
    /// magic.pas:SpellConeOfCold: a cone of 2 rays, half the caster level (at least 1) long, takes its targets; caster-level d4 plus the level.
    /// </summary>
    public void SpellConeOfCold()
    {
        var shapes = Shapes ?? throw new InvalidOperationException("A cone of cold needs the arena's shapes.");
        var caster = Caster;
        var roll = Level;
        var half = (byte)((roll + 1) / 2);
        if (half < 1)
        {
            half = 1;
        }

        var slots = shapes.CollectConeTargets(
            (byte)(Array.IndexOf(AllCreatures.ToArray(), caster) + 1), (byte)caster.X, (byte)caster.Y,
            unchecked((byte)State.TargetX), unchecked((byte)State.TargetY), 2, half);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        ResolveSpell(State.CurrentSpellIndex, 0, false, unchecked((byte)(engine.RollDamageDice(roll, 4) + roll)), 0x0A);
    }

    /// <summary>magic.pas:SpellHarm: leaves the first target 1d4 hit points or fewer.</summary>
    // SOURCE DEFECT: magic.pas deals hit points - 1d4 without checking it is positive; a target at or below the die takes the Byte that
    // wraps (255 for 1 less than nothing), which kills it.
    public void SpellHarm()
    {
        if (First is not { } target)
        {
            return;
        }

        State.ElementMask = 0x08;
        engine.InflictNonWeaponDamage(target, unchecked((byte)(target.Character.CurrentHitPoints - engine.Roll(1, 4))), 0, false);
    }

    /// <summary>
    /// magic.pas:SpellSlayLiving: the first target dies unless it saves (type 4) or is immune ($08), then takes 2d8 + 1 instead; an effect
    /// that cancels the spell (it zeroes the damage on the effect-added condition) leaves it unaffected.
    /// </summary>
    public void SpellSlayLiving()
    {
        if (First is not { } target)
        {
            return;
        }

        State.ElementMask = Elemental;
        State.CurrentDamage = 67;
        engine.Trigger(EffectAdded, target);
        if (State.CurrentDamage == 0)
        {
            return;
        }

        if (!engine.Host.RollSavingThrow(target, 4, 0) && (target.ImmunityFlags & 0x08) == 0)
        {
            engine.KillCreature(target, CreatureStatus.Dead, SpellTexts.Slain);
        }
        else
        {
            State.ElementMask = 0x08;
            engine.InflictNonWeaponDamage(target, unchecked((byte)(engine.RollDamageDice(2, 8) + 1)), 0, false);
        }
    }

    /// <summary>magic.pas:SpellDisintegrate: the first target dies unless it saves (type 4) or an effect cancels the spell.</summary>
    public void SpellDisintegrate()
    {
        if (First is not { } target)
        {
            return;
        }

        State.ElementMask = Elemental;
        State.CurrentDamage = 255;
        engine.Trigger(EffectAdded, target);
        if (State.CurrentDamage != 0 && !engine.Host.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Dead, SpellTexts.Disintegrates);
        }
    }

    /// <summary>
    /// magic.pas:SpellDeathSpell: a budget of 4d20 x 2 is spent on the targets in list order, each costing 1, 2, 8, 16 or 20 by its highest
    /// level (at level 6, 20 above 51 maximum hit points; above level 8, 162). A target the budget covers dies; an immune one, or one it
    /// cannot cover, leaves the list.
    /// </summary>
    public void SpellDeathSpell()
    {
        State.AreaSpellActive = 1;
        State.ElementMask = Elemental;
        var budget = (int)unchecked((byte)(engine.Roll(4, 20) * 2));
        State.SpellBudget = (byte)budget;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            var cost = target.HighestLevel switch
            {
                0 => 1,
                1 => 2,
                2 or 3 => 8,
                4 or 5 => 16,
                6 => target.Character.MaximumHitPoints <= 51 ? 16 : 20,
                7 or 8 => 20,
                _ => 162,
            };
            State.SpellCost = unchecked((byte)cost);
            if ((target.ImmunityFlags & 0x08) == 0 && budget >= cost)
            {
                budget -= cost;
                State.SpellBudget = (byte)budget;
                engine.KillCreature(target, CreatureStatus.Dead, SpellTexts.DropsDead);
            }
            else
            {
                State.SpellTargets[index] = null;
            }
        }
    }
}
