using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Spells;

// magic.pas (DKK line numbers): the disabling spells: hold, sleep, fear, confusion, blindness and the like. The two Charm Person
// spells stay each game's own (decision MG-2).
// The messages are printed through engine.Messages (audited 2026-12-23). Unimplemented: the pauses after them.
public abstract partial class SpellCaster<TCreature>
{
    // What the disabling spells ask of the game's character.

    protected abstract CharacterClass ClassOf(TCreature creature);

    /// <summary>saves[4], the save against spells.</summary>
    protected abstract byte SaveAgainstSpells(TCreature creature);

    protected abstract void SetSaveAgainstSpells(TCreature creature, byte value);

    protected const byte Entangled = 6;
    protected const byte Charm = 11;
    protected const byte Dancing = 57;
    protected const byte Sleep = 53;
    protected const byte Confused = 35;
    protected const byte Fear = 111;
    protected const byte FearSpell = 84;
    protected const byte ConfusionSpell = 82;
    protected const byte EntangleSpell = 78;
    protected const byte IrresistibleDance = 113;
    protected const byte AnimatedPlayer = 0xB3;
    protected const byte DefenderArmorClass = 11;

    private void RegisterDisabling()
    {
        Register(21, SpellSleep);
        foreach (var spell in new byte[] { 23, 49, 94 })
        {
            Register(spell, SpellHold);
        }

        foreach (var spell in new byte[] { 25, 102 })
        {
            Register(spell, SpellSilence);
        }

        Register(38, SpellCauseBlindness);
        Register(48, SpellHaste);
        Register(55, SpellSlow);
        Register(57, SpellPotionOfSpeed);
        Register(61, SpellWandOfParalyzation);
        Register(78, SpellEntangle);
        Register(79, SpellFaerieFire);
        Register(81, SpellCharmMonsters);
        Register(82, SpellConfusion);
        Register(84, SpellFear);
        Register(93, SpellFeeblemind);
        Register(110, SpellPowerWordStun);
        Register(111, SpellMassCharm);
        Register(113, SpellIrresistibleDance);
        Register(114, SpellPowerWordBlind);
    }

    protected void RunHandlerIfAffected(TCreature creature, byte effect)
    {
        if (EffectEngine<TCreature>.Find(creature, effect) is { } node)
        {
            engine.CallHandler(effect, creature, node, false);
        }
    }

    protected byte CasterSideStrength(int multiplier) =>
        unchecked((byte)(Level + (int)Caster.Side * multiplier));

    /// <summary>magic.pas:SpellCharmMonsters: gives each target that fails its save the charm effect and runs its handler.</summary>
    // SOURCE DEFECT (C# requirement): magic.pas:2330-2339 look for the effect on targets that may be nil (a dropped target); those are skipped.
    public void SpellCharmMonsters()
    {
        ApplyEffectToTargets(0, SpellTexts.CharmedText);
        foreach (var target in State.SpellTargets.OfType<TCreature>())
        {
            RunHandlerIfAffected(target, Charm);
        }
    }

    /// <summary>
    /// magic.pas:SpellMassCharm: charms the targets in list order while their highest levels add up to no more than twice the caster level
    /// (those that are not charmable, or bigger than one cell, are unaffected); each saves against it.
    /// </summary>
    public void SpellMassCharm()
    {
        var done = false;
        byte total = 0;
        var limit = unchecked((byte)(Level * 2));
        for (var index = 0; index < State.SpellTargets.Count && !done; index++)
        {
            if (State.SpellTargets[index] is not { } current)
            {
                continue;
            }

            if ((current.TypeFlags & 0x02) == 0 || current.Character.IconDimensions > 1)
            {
                engine.Messages.CreatureMessage(current, SpellTexts.Unaffected, true);
                continue;
            }

            var state = (byte)current.HighestLevel;
            if (state + total <= limit)
            {
                total = unchecked((byte)(total + state));
                done = total == limit;
                var level = Level;
                engine.AddEffectWithMessage(
                    current, Charm, Duration(State.CurrentSpellIndex, level),
                    unchecked((byte)(level + (int)Caster.Side * 0x80)), true, true, engine.Host.RollSavingThrow(current, 4, 0), SpellTexts.CharmedText);
                RunHandlerIfAffected(current, Charm);
            }
        }
    }

    /// <summary>
    /// magic.pas:SpellHold: holds the targets with a save modifier by their number: -2 (Hold Person, cleric) or -3 for one, -1 for two, 0
    /// for three or four.
    /// </summary>
    // SOURCE DEFECT: magic.pas:1558-1566 leave the modifier unset for no targets or more than four (undefined memory); it is 0 here.
    public void SpellHold()
    {
        byte value = State.SpellTargets.Count switch
        {
            1 => State.CurrentSpellIndex == HoldPersonCleric ? (byte)254 : (byte)253,
            2 => 255,
            _ => 0,
        };
        ApplyEffectToTargets(value, SpellTexts.Held);
    }

    /// <summary>
    /// magic.pas:SpellSleep: a pool of 4d4 hit dice spent greedily in target order. A target costs 1 (level 0 or 1), 2, 4, 6, 10 (level 5, a
    /// monster) or 20; animated targets, those already asleep and those the pool cannot pay for are dropped.
    /// </summary>
    public void SpellSleep()
    {
        State.AreaSpellActive = 1;
        var budget = (int)engine.Roll(4, 4);
        State.SpellBudget = (byte)budget;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            var cost = target.HighestLevel switch
            {
                0 or 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => target.Race == Race.Monster ? 10 : 20,
                _ => 20,
            };
            State.SpellCost = (byte)cost;
            if (target.Character.Status != CreatureStatus.Animated && EffectEngine<TCreature>.Find(target, Sleep) is null && budget >= cost)
            {
                budget -= cost;
                State.SpellBudget = (byte)budget;
            }
            else
            {
                State.SpellTargets[index] = null;
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0, SpellTexts.FallsAsleep);
    }

    /// <summary>magic.pas:SpellConfusion: at most 2d8 targets, each confused unless it saves.</summary>
    public void SpellConfusion()
    {
        var maximum = engine.Roll(2, 8);
        if (State.SpellTargets.Count > maximum)
        {
            State.SpellTargets.RemoveRange(maximum, State.SpellTargets.Count - maximum);
        }

        foreach (var target in State.SpellTargets.OfType<TCreature>().ToList())
        {
            var saved = engine.Host.RollSavingThrow(target, 4, 0);
            engine.AddEffectWithMessage(
                target, Confused, Duration(ConfusionSpell, engine.Host.CasterLevel(ConfusionSpell)),
                0, false, true, saved, SpellTexts.Confused);
        }
    }

    /// <summary>
    /// magic.pas:SpellFear: a 3-ray cone 6 cells long; each target that fails its save runs away (panicked, on quick fight, an
    /// animated player when it was a player, with no target).
    /// </summary>
    public void SpellFear()
    {
        var shapes = Shapes ?? throw new InvalidOperationException("Fear needs the arena's shapes.");
        var caster = Caster;
        var casterSlot = (byte)(Array.IndexOf(AllCreatures.ToArray(), caster) + 1);
        var slots = shapes.CollectConeTargets(
            casterSlot, (byte)caster.X, (byte)caster.Y, unchecked((byte)State.TargetX), unchecked((byte)State.TargetY), 3, 6);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        foreach (var current in State.SpellTargets.OfType<TCreature>().ToList())
        {
            if (engine.Host.RollSavingThrow(current, 4, 0))
            {
                engine.Messages.CreatureMessage(current, SpellTexts.Unaffected, true);
                continue;
            }

            engine.AddEffectWithMessage(
                current, Fear, Duration(FearSpell, engine.Host.CasterLevel(FearSpell)), 0, true, true, false, SpellTexts.RunsAway);
            if (EffectEngine<TCreature>.Find(current, Fear) is not null)
            {
                current.Panicked = true;
                current.QuickFight = true;
                if (current.Npc <= 0x7F)
                {
                    current.Npc = AnimatedPlayer;
                }

                current.Target = null;
            }
        }
    }

    /// <summary>
    /// magic.pas:SpellFeeblemind: the first target's save against spells is worsened for the cast (a cleric's by 1, a mage's by 4 the other way,
    /// anyone else's by 2), then restored.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2493-2509 add to and take from the Byte saves[4], so a cleric with a save of 0 wraps to 255 for the cast.
    public void SpellFeeblemind()
    {
        if (First is not { } target)
        {
            return;
        }

        var saved = SaveAgainstSpells(target);
        unchecked
        {
            SetSaveAgainstSpells(target, ClassOf(target) switch
            {
                CharacterClass.Cleric => (byte)(saved - 1),
                CharacterClass.Mage => (byte)(saved + 4),
                _ => (byte)(saved + 2),
            });
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0);
        // DECIDED (user, 2026-12-24 MG-9 and 2026-12-25): Feeblemind, with DQK's handler, not the source's two-level drain.
        if (EffectEngine<TCreature>.Find(target, Feebleminded) is not null)
        {
            engine.CallHandler(Feebleminded, target, null, false);
        }

        SetSaveAgainstSpells(target, saved);
    }

    /// <summary>
    /// magic.pas:SpellPowerWordStun: stuns the first target for 4d4, 2d4 or 1d4 rounds by its hit points (1..30, 31..60, 61..90), and for
    /// 0 above that or at 0 hit points.
    /// </summary>
    public void SpellPowerWordStun()
    {
        if (First is not { } target)
        {
            return;
        }

        var value = target.Character.CurrentHitPoints switch
        {
            >= 1 and <= 30 => engine.Roll(4, 4),
            >= 31 and <= 60 => engine.Roll(2, 4),
            >= 61 and <= 90 => engine.Roll(1, 4),
            _ => (byte)0,
        };
        var row = Row(State.CurrentSpellIndex);
        engine.AddEffectWithMessage(target, row.EffectId, value, Level, false, row.SaveEffect == 1, false, SpellTexts.Stunned);
    }

    /// <summary>
    /// magic.pas:SpellPowerWordBlind: blinds the targets in order while their maximum hit points (each at most 100) add up to no more than 100.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2617-2650 roll 1d4 + 1 (times 10 below 51 in total) for a threshold the spell never uses; the roll is made and thrown away.
    public void SpellPowerWordBlind()
    {
        var total = 0;
        foreach (var target in State.SpellTargets.OfType<TCreature>())
        {
            var maximum = target.Character.MaximumHitPoints;
            if (total > 100)
            {
                break;
            }

            if (maximum <= 100 && maximum + total <= 100)
            {
                total += maximum;
            }
        }

        engine.Roll(1, 4);
        total = 0;
        foreach (var target in State.SpellTargets.OfType<TCreature>().ToList())
        {
            if (total > 100)
            {
                break;
            }

            var maximum = target.Character.MaximumHitPoints;
            if (maximum <= 100 && maximum + total <= 100)
            {
                total += maximum;
                engine.AddEffectWithMessage(
                    target, 33, Duration(State.CurrentSpellIndex, Level), 0, false, false, false, SpellTexts.BlindText);
            }
        }
    }

    /// <summary>magic.pas:SpellFaerieFire: the spell's effect on the targets that fail their save.</summary>
    public void SpellFaerieFire() => ApplyEffectToTargets(0, SpellTexts.Highlighted);

    /// <summary>magic.pas:SpellEntangle: outside a dungeon only, each target is entangled unless it saves.</summary>
    public void SpellEntangle()
    {
        if (InDungeon)
        {
            return;
        }

        foreach (var target in State.SpellTargets.OfType<TCreature>().ToList())
        {
            var saved = engine.Host.RollSavingThrow(target, 4, 0);
            engine.AddEffectWithMessage(
                target, Entangled, Duration(EntangleSpell, engine.Host.CasterLevel(EntangleSpell)),
                0, false, true, saved, SpellTexts.Entangled);
        }
    }

    /// <summary>
    /// magic.pas:SpellIrresistibleDance: an attack roll against the first target's armor class makes it dance (entangled and dancing) for the
    /// spell's duration.
    /// </summary>
    public void SpellIrresistibleDance()
    {
        if (First is not { } target)
        {
            return;
        }

        engine.Host.RecalcStats(target);
        engine.Trigger(DefenderArmorClass, target);
        if (!AttackRoll(Caster, target))
        {
            return;
        }

        var level = engine.Host.CasterLevel(IrresistibleDance);
        var duration = Duration(IrresistibleDance, level);
        engine.AddEffectWithMessage(target, Entangled, duration, level, false, false, false);
        engine.AddEffectWithMessage(target, Dancing, duration, level, false, false, false, SpellTexts.Dancing);
    }

    /// <summary>magic.pas:SpellSilence.</summary>
    public void SpellSilence() => ResolveCurrent(0, SpellTexts.Silenced);

    /// <summary>magic.pas:SpellCauseBlindness.</summary>
    public void SpellCauseBlindness() => ResolveCurrent(0, SpellTexts.BlindText);

    /// <summary>magic.pas:SpellWandOfParalyzation.</summary>
    public void SpellWandOfParalyzation() => ResolveCurrent(0, SpellTexts.Paralyzed);

    /// <summary>magic.pas:SpellHaste: the caster's own side, those slowed only lose the slowing.</summary>
    public void SpellHaste() => HasteSlowLogic(SlowedEffect, Caster.Side, SpellTexts.HastedText);

    /// <summary>magic.pas:SpellSlow: the caster's enemies, those hasted only lose the haste.</summary>
    public void SpellSlow() => HasteSlowLogic(HastedEffect, Caster.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player, SpellTexts.SlowedText);

    /// <summary>magic.pas:SpellPotionOfSpeed: removes Slow from the first target, or else gives it the potion's effect.</summary>
    public void SpellPotionOfSpeed()
    {
        if (First is { } target && !engine.RemoveEffectWithMessage(target, SlowedEffect))
        {
            ResolveCurrent(0, SpellTexts.HastedText);
        }
    }
}
