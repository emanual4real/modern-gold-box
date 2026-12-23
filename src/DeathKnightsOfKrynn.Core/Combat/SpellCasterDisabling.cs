using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the disabling spells: charm, hold, sleep, fear, confusion, blindness and the like.
// Unimplemented: the remaining messages ("is charmed", "is held", "falls asleep", "runs away", "is confused", "is blind", "is entangled", "is stunned", "is
// highlighted", "is unaffected", "is not charmed", "dancing") and the pauses.
public sealed partial class SpellCaster
{
    private const byte Entangled = 6;
    private const byte Charm = 11;
    private const byte Dancing = 57;
    private const byte Sleep = 53;
    private const byte DrainTwo = 68;
    private const byte Confused = 35;
    private const byte Fear = 111;
    private const byte FearSpell = 84;
    private const byte ConfusionSpell = 82;
    private const byte EntangleSpell = 78;
    private const byte IrresistibleDance = 113;
    private const byte AnimatedPlayer = 0xB3;
    private const byte DefenderArmorClass = 11;

    private void RegisterDisabling()
    {
        Register(4, SpellCharmPersonOrMammal);
        foreach (var spell in new byte[] { 10, 106 })
        {
            Register(spell, SpellCharmPerson);
        }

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

    private void RunHandlerIfAffected(RoundCreature creature, byte effect)
    {
        if (CharacterRules.HasEffect(creature.Character, effect) is { } node)
        {
            engine.CallHandler(effect, creature, node, false);
        }
    }

    private byte CasterSideStrength(int multiplier) =>
        unchecked((byte)(Level + Caster.Character.Combat.Side * multiplier));

    /// <summary>magic.pas:SpellCharmPersonOrMammal: a person (any race but monster) or a monster with flag $10 is charmed for the caster's side.</summary>
    public void SpellCharmPersonOrMammal()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Identity.Race < Race.Monster || (target.Character.Identity.TypeFlags & 0x10) != 0)
        {
            ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, CombatMessageText.Charmed);
            RunHandlerIfAffected(target, Charm);
        }
        else
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.NotCharmed, true);
        }
    }

    /// <summary>magic.pas:SpellCharmPerson: a monster without the charmable flag ($02), or one bigger than one combat cell, is unaffected.</summary>
    public void SpellCharmPerson()
    {
        if (First is not { } target)
        {
            return;
        }

        var identity = target.Character.Identity;
        if ((identity.Race == Race.Monster && (identity.TypeFlags & 0x02) == 0) || target.Character.Appearance.IconDimensions > 1)
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.Unaffected, true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, CombatMessageText.CharmedText);
        RunHandlerIfAffected(target, Charm);
    }

    /// <summary>magic.pas:SpellCharmMonsters: gives every target the charm effect (the last never saves, see ApplyEffectToTargets) and runs its handler.</summary>
    // SOURCE DEFECT (C# requirement): magic.pas:2330-2339 look for the effect on targets that may be nil (a dropped target); those are skipped.
    public void SpellCharmMonsters()
    {
        ApplyEffectToTargets(0, CombatMessageText.CharmedText);
        foreach (var target in State.SpellTargets.OfType<RoundCreature>())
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

            if ((current.Character.Identity.TypeFlags & 0x02) == 0 || current.Character.Appearance.IconDimensions > 1)
            {
                engine.Messages.CreatureMessage(current, CombatMessageText.Unaffected, true);
                continue;
            }

            var state = (byte)current.Character.Progression.HighestLevel;
            if (state + total <= limit)
            {
                total = unchecked((byte)(total + state));
                done = total == limit;
                var level = Level;
                engine.AddEffectWithMessage(
                    current, Charm, SpellRules.CalcSpellDuration(State.CurrentSpellIndex, level, engine.Roll),
                    unchecked((byte)(level + Caster.Character.Combat.Side * 0x80)), true, true, engine.Services.RollSavingThrow(current, 4, 0), CombatMessageText.CharmedText);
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
        ApplyEffectToTargets(value, CombatMessageText.Held);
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

            var cost = target.Character.Progression.HighestLevel switch
            {
                0 or 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => target.Character.Identity.Race == Race.Monster ? 10 : 20,
                _ => 20,
            };
            State.SpellCost = (byte)cost;
            if (target.Character.Status != CreatureStatus.Animated && CharacterRules.HasEffect(target.Character, Sleep) is null && budget >= cost)
            {
                budget -= cost;
                State.SpellBudget = (byte)budget;
            }
            else
            {
                State.SpellTargets[index] = null;
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0, CombatMessageText.FallsAsleep);
    }

    /// <summary>magic.pas:SpellConfusion: at most 2d8 targets, each confused unless it saves.</summary>
    public void SpellConfusion()
    {
        var maximum = engine.Roll(2, 8);
        if (State.SpellTargets.Count > maximum)
        {
            State.SpellTargets.RemoveRange(maximum, State.SpellTargets.Count - maximum);
        }

        foreach (var target in State.SpellTargets.OfType<RoundCreature>().ToList())
        {
            var saved = engine.Services.RollSavingThrow(target, 4, 0);
            engine.AddEffectWithMessage(
                target, Confused, SpellRules.CalcSpellDuration(ConfusionSpell, engine.Services.CasterLevel(ConfusionSpell), engine.Roll),
                0, false, true, saved, CombatMessageText.Confused);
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
        var casterSlot = (byte)(Array.IndexOf(engine.Services.Creatures.ToArray(), caster) + 1);
        var slots = shapes.CollectConeTargets(
            casterSlot, (byte)caster.X, (byte)caster.Y, unchecked((byte)State.TargetX), unchecked((byte)State.TargetY), 3, 6);
        State.SpellTargets.Clear();
        State.SpellTargets.AddRange(slots.Select(CreatureOfSlot));
        foreach (var current in State.SpellTargets.OfType<RoundCreature>().ToList())
        {
            if (engine.Services.RollSavingThrow(current, 4, 0))
            {
                engine.Messages.CreatureMessage(current, CombatMessageText.Unaffected, true);
                continue;
            }

            engine.AddEffectWithMessage(
                current, Fear, SpellRules.CalcSpellDuration(FearSpell, engine.Services.CasterLevel(FearSpell), engine.Roll), 0, true, true, false, CombatMessageText.RunsAway);
            if (CharacterRules.HasEffect(current.Character, Fear) is not null)
            {
                current.Panicked = true;
                var identity = current.Character.Identity;
                current.Character.Combat.QuickFight = 1;
                current.Character.Identity = identity.Npc <= 0x7F ? identity.With(_w => { _w.Npc = AnimatedPlayer; }) : identity;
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

        var saves = target.Character.Combat.SavingThrows.ToArray();
        var saved = saves[4];
        unchecked
        {
            saves[4] = target.Character.Identity.CharacterClass switch
            {
                CharacterClass.Cleric => (byte)(saves[4] - 1),
                CharacterClass.Mage => (byte)(saves[4] + 4),
                _ => (byte)(saves[4] + 2),
            };
        }

        target.Character.Combat.SavingThrows = saves;
        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0);
        if (CharacterRules.HasEffect(target.Character, DrainTwo) is not null)
        {
            engine.CallHandler(DrainTwo, target, null, false);
        }

        var restored = target.Character.Combat.SavingThrows.ToArray();
        restored[4] = saved;
        target.Character.Combat.SavingThrows = restored;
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

        var value = target.Character.HitPoints.Current switch
        {
            >= 1 and <= 30 => engine.Roll(4, 4),
            >= 31 and <= 60 => engine.Roll(2, 4),
            >= 61 and <= 90 => engine.Roll(1, 4),
            _ => (byte)0,
        };
        var row = SpellTable.Get(State.CurrentSpellIndex) ?? default;
        engine.AddEffectWithMessage(target, row.EffectId, value, Level, false, row.SaveEffect == 1, false, CombatMessageText.Stunned);
    }

    /// <summary>
    /// magic.pas:SpellPowerWordBlind: blinds the targets in order while their maximum hit points (each at most 100) add up to no more than 100.
    /// </summary>
    // SOURCE DEFECT: magic.pas:2617-2650 roll 1d4 + 1 (times 10 below 51 in total) for a threshold the spell never uses; the roll is made and thrown away.
    public void SpellPowerWordBlind()
    {
        var total = 0;
        foreach (var target in State.SpellTargets.OfType<RoundCreature>())
        {
            var maximum = target.Character.HitPoints.Maximum;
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
        foreach (var target in State.SpellTargets.OfType<RoundCreature>().ToList())
        {
            if (total > 100)
            {
                break;
            }

            var maximum = target.Character.HitPoints.Maximum;
            if (maximum <= 100 && maximum + total <= 100)
            {
                total += maximum;
                engine.AddEffectWithMessage(
                    target, 33, SpellRules.CalcSpellDuration(State.CurrentSpellIndex, Level, engine.Roll), 0, false, false, false, CombatMessageText.BlindText);
            }
        }
    }

    /// <summary>magic.pas:SpellFaerieFire: the spell's effect on the targets, the last without a save.</summary>
    public void SpellFaerieFire() => ApplyEffectToTargets(0, CombatMessageText.Highlighted);

    /// <summary>magic.pas:SpellEntangle: outside a dungeon only, each target is entangled unless it saves.</summary>
    public void SpellEntangle()
    {
        if (InDungeon)
        {
            return;
        }

        foreach (var target in State.SpellTargets.OfType<RoundCreature>().ToList())
        {
            var saved = engine.Services.RollSavingThrow(target, 4, 0);
            engine.AddEffectWithMessage(
                target, Entangled, SpellRules.CalcSpellDuration(EntangleSpell, engine.Services.CasterLevel(EntangleSpell), engine.Roll),
                0, false, true, saved, CombatMessageText.Entangled);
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

        engine.Services.RecalcStats(target);
        engine.Trigger(DefenderArmorClass, target);
        if (!attackRoll(Caster, target))
        {
            return;
        }

        var level = engine.Services.CasterLevel(IrresistibleDance);
        var duration = SpellRules.CalcSpellDuration(IrresistibleDance, level, engine.Roll);
        engine.AddEffectWithMessage(target, Entangled, duration, level, false, false, false);
        engine.AddEffectWithMessage(target, Dancing, duration, level, false, false, false, CombatMessageText.Dancing);
    }

    /// <summary>magic.pas:SpellSilence.</summary>
    public void SpellSilence() => ResolveCurrent(0, CombatMessageText.Silenced);

    /// <summary>magic.pas:SpellCauseBlindness.</summary>
    public void SpellCauseBlindness() => ResolveCurrent(0, CombatMessageText.BlindText);

    /// <summary>magic.pas:SpellWandOfParalyzation.</summary>
    public void SpellWandOfParalyzation() => ResolveCurrent(0, CombatMessageText.Paralyzed);

    /// <summary>magic.pas:SpellHaste: the caster's own side, those slowed only lose the slowing.</summary>
    public void SpellHaste() => HasteSlowLogic(SlowedEffect, Caster.Character.Combat.Side, CombatMessageText.HastedText);

    /// <summary>magic.pas:SpellSlow: the caster's enemies, those hasted only lose the haste.</summary>
    public void SpellSlow() => HasteSlowLogic(HastedEffect, (sbyte)CharacterRules.EnemyTeam(Caster.Character), CombatMessageText.SlowedText);

    /// <summary>magic.pas:SpellPotionOfSpeed: removes Slow from the first target, or else gives it the potion's effect.</summary>
    public void SpellPotionOfSpeed()
    {
        if (First is { } target && !engine.RemoveEffectWithMessage(target, SlowedEffect))
        {
            ResolveCurrent(0, CombatMessageText.HastedText);
        }
    }
}
