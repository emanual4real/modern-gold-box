using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The handlers of spell and item effects that protect, dispel or disrupt (effhndlr.pas, DKK).</summary>
// Unimplemented: the fireball icon and sound of
// Immolate (CharHlp.ScatterCombatIcon); the pauses; the reflected spell's moving icon (CharHlp.
// BuildIconFacings and CombatAnimateMovingIcon).
internal static class SpellEffectHandlers
{
    private const byte Snakes = 3;
    private const byte SpiritualHammer = 23;
    private const byte MirrorImage = 28;
    private const byte MajorGlobe = 59;
    private const byte MinorGlobe = 63;
    private const byte ReflectSpell = 71;
    private const byte DispellingEvil = 4;
    private const byte Charm = 11;
    private const byte DispelEvil = 34;
    private const byte Confused = 35;
    private const byte Slowed = 42;
    private const byte Held = 52;
    private const byte MindBlank = 58;
    private const byte BurstAroundSelf = 70;
    private const byte IronSkin = 60;
    private const byte Feebleminded = 61;
    private const byte FireHealsShockSlows = 87;
    private const byte Fear = 111;
    private const byte Disruption = 117;

    public static void Register(EffectEngine engine)
    {
        engine.Register(Snakes, SticksToSnakes);
        engine.Register(DispellingEvil, DispelEvilHandler);
        engine.Register(DispelEvil, DispelEvilTouch);
        engine.Register(MindBlank, MindBlankHandler);
        engine.Register(IronSkin, IronSkinHandler);
        engine.Register(FireHealsShockSlows, IronGolem);
        engine.Register(Disruption, DisruptionHandler);
        engine.Register(BurstAroundSelf, Immolate);
        engine.Register(SpiritualHammer, SpiritualHammerHandler);
        engine.Register(MirrorImage, MirrorImageHandler);
        engine.Register(MajorGlobe, (e, _) => GlobeCancels(e, 5));
        engine.Register(MinorGlobe, (e, _) => GlobeCancels(e, 4));
        engine.Register(ReflectSpell, ReflectSpellHandler);
    }

    // EffSticksToSnakes (711-724): the snakes fight in place of the creature's attacks: each round they use up its attacks left
    // from their strength (the number of snakes), and when none are left the effect ends. Its actions end.
    private static void SticksToSnakes(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        var amount = unchecked((byte)(creature.AttacksLeft1 + creature.AttacksLeft2));
        if (call.Node is { } node && node.Strength > amount)
        {
            EffectEngine.ReplaceNode(creature, node, node.With(_w => { _w.Strength = (byte)(node.Strength - amount); }));
        }
        else
        {
            engine.RemoveEffect(creature, Snakes);
        }

        engine.Messages.NameAnimation(creature, true, CombatMessageText.FightingSnakes);
        CombatAi.EndActions(creature);
    }

    // EffDispelEvil (726-730), for the effect Dispelling evil: 7 off the attack roll against an attacker of the evil kind ($01).
    // The current character is the attacker, not the creature with the effect.
    private static void DispelEvilHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed && engine.State.CurrentCreature is { } attacker && (attacker.Character.Identity.TypeFlags & 0x01) != 0)
        {
            engine.Combat.CurrentAttackRoll -= 7;
        }
    }

    // EffDispelEvilTouch (984-998): in combat, a touch on a target of the evil kind that fails a type 4 save sends it away (status
    // Gone) and spends both dispel effects.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (987-989); C# does nothing for a creature with none.
    private static void DispelEvilTouch(EffectEngine engine, EffectCall call)
    {
        if (call.Removed || !engine.Combat.InCombat || call.Creature.Target is not { } target)
        {
            return;
        }

        if ((target.Character.Identity.TypeFlags & 0x01) != 0 && !engine.Services.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Gone, CombatMessageText.Dispelled);
            engine.RemoveEffect(call.Creature, DispellingEvil);
            engine.RemoveEffect(call.Creature, DispelEvil);
        }
        else
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.ResistsDispelEvil, true);
            engine.Messages.Pause();
        }
    }

    // EffMindBlank (1171-1178): charm, confusion, hold, feeblemind and fear are refused.
    // SOURCE DEFECT: no condition lists effect 58 (fxengine.pas:331-514), so the handler registered for it (effhndlr.pas:1898) is
    // never called in play; the port keeps that and the condition table does not list it either.
    private static void MindBlankHandler(EffectEngine engine, EffectCall call)
    {
        foreach (var effect in new[] { Charm, Confused, Held, Feebleminded, Fear })
        {
            engine.NullifyAttack(effect);
        }
    }

    // EffIronSkin (1186-1190): armor class 4 better, front and rear.
    private static void IronSkinHandler(EffectEngine engine, EffectCall call) =>
        RollEffectHandlers.ChangeArmorClass(call.Creature, -4, -4);

    // EffIronGolem (1557-1570): magical fire heals the creature by the damage; electricity slows it for 3 minutes; every attack,
    // whatever its element, then does no damage. The hit point sum is a Byte in the source and wraps before the cap.
    private static void IronGolem(EffectEngine engine, EffectCall call)
    {
        var mask = engine.State.ElementMask;
        if ((mask & 0x01) != 0 && (mask & 0x08) != 0)
        {
            var hitPoints = call.Creature.Character.HitPoints;
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Healed, true);
            var healed = unchecked((byte)(hitPoints.Current + engine.State.CurrentDamage));
            call.Creature.Character.HitPoints = hitPoints.With(_w => { _w.Current = healed > hitPoints.Maximum ? hitPoints.Maximum : healed; });
        }
        else if ((mask & 0x04) != 0)
        {
            EffectEngine.AddEffect(call.Creature, Slowed, 3, 255, false);
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.IsSlowed, true);
        }

        engine.NullifyAttack(0);
    }

    // EffImmolate (1387-1402): a burst of fire around the creature: everything in the cells next to it, friend or foe, takes 1d6
    // of fire (no save).
    private static void Immolate(EffectEngine engine, EffectCall call)
    {
        foreach (var target in engine.Services.BuildTargetList(call.Creature, 1).Skip(1).ToList())
        {
            engine.State.ElementMask = 0x01;
            engine.InflictNonWeaponDamage(target, engine.RollDamageDice(1, 6), 0, false);
        }
    }

    // EffDisruption (1807-1817): in combat, double damage against a target of kind $02, else a target that is undead (any undead
    // level) is sent away.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (1811-1812); C# does nothing for a creature with none.
    private static void DisruptionHandler(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat || call.Removed || call.Creature.Target is not { } target)
        {
            return;
        }

        if ((target.Character.Identity.TypeFlags & 0x02) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
        else if (target.Character.Combat.LevelUndead != 0)
        {
            engine.KillCreature(target, CreatureStatus.Gone, CombatMessageText.Disrupted);
        }
    }

    // EffMirrorImage (935-945): an attack that rolls above 1 on d(strength div 16 + 1) strikes an image: it is cancelled and the
    // effect loses 1 strength, and at 0 the effect ends. A spell aimed at an area never strikes an image.
    // SOURCE DEFECT: effhndlr.pas:936,940-942 the images are strength div 16 (the interface comment, 150-153) but each image
    // struck takes only 1 off the strength, and below 16 the die is d1, so no further image is ever struck and the effect
    // never reaches 0 by this path. Kept as written.
    private static void MirrorImageHandler(EffectEngine engine, EffectCall call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        if (engine.Roll(1, (byte)(node.Strength / 0x10 + 1)) > 1
            && (engine.State.CurrentSpellIndex == 0 || engine.State.AreaSpellActive == 0))
        {
            engine.NullifyAttack(0);
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.LostImage, true);
            var strength = unchecked((byte)(node.Strength - 1));
            EffectEngine.ReplaceNode(call.Creature, node, node.With(_w => { _w.Strength = strength; }));
            if (strength == 0)
            {
                engine.RemoveEffect(call.Creature, MirrorImage);
            }
        }
    }

    // EffMajorGlobe (1180-1184) and EffMinorGlobe (1199-1203): while a spell is being cast, one below the globe's level (5 for
    // the major globe, 4 for the minor) is cancelled.
    // SOURCE DEFECT (C# requirement): effhndlr.pas:1181,1200 index the spell table by currentSpellIndex, which can be a value
    // past the table's 114 rows; the Pascal reads whatever follows the table. A spell with no row cancels nothing here.
    private static void GlobeCancels(EffectEngine engine, int below)
    {
        if (engine.State.CurrentSpellIndex > 0 && SpellTable.Get(engine.State.CurrentSpellIndex) is { } spell
            && spell.Level < below)
        {
            engine.NullifyAttack(0);
        }
    }

    // EffReflectSpell (1404-1422): a spell whose targeting is above 14 is always turned back on its caster, and one below 8
    // one time in ten. The spell's targets that were the creature become the caster, the spell is aimed at the caster's cell,
    // and the creature the remaining effects (and the caller) act on is the caster.
    // SOURCE DEFECT (C# requirement): effhndlr.pas:1405-1406 index the spell table by currentSpellIndex, which is 0 when no spell
    // is being cast (outside the table). The Pascal reads the memory before the table; no spell is reflected here. The d10 is
    // still rolled first, as the Pascal does.
    // The "reflects the spell" message is printed. Unimplemented: the moving icon (CharHlp.BuildIconFacings, CombatAnimateMovingIcon).
    private static void ReflectSpellHandler(EffectEngine engine, EffectCall call)
    {
        var row = SpellTable.Get(engine.State.CurrentSpellIndex);
        var roll = engine.Roll(1, 10);
        if (row is not { } spell || engine.State.CurrentCreature is not { } caster)
        {
            return;
        }

        if ((roll == 1 && spell.Targeting < 8) || spell.Targeting > 14)
        {
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.ReflectsSpell, false);
            engine.State.TargetX = caster.X;
            engine.State.TargetY = caster.Y;
            var targets = engine.State.SpellTargets;
            for (var index = 0; index < targets.Count; index++)
            {
                if (ReferenceEquals(targets[index], call.Creature))
                {
                    targets[index] = caster;
                }
            }

            engine.State.Redirect = caster;
        }
    }

    // EffSpiritualHammer (874-913): removing the effect takes away the creature's first hammer (type 6, third name id 121). Adding
    // it gives a +1 hammer (effect 23, special $80) unless the creature has one or already carries 16 items. The statistics are
    // worked out again either way.
    // SOURCE DEFECT: effhndlr.pas:896-905 look for the new hammer in the item list, but the loop steps on to the next item after
    // the match before it ends; the new hammer is appended last, so the search ends on nothing and the hammer is never readied,
    // although the source means to ready it when the weapon hand is empty (and would ready the item after it otherwise).
    // Kept as written. The "gains an item" message is printed.
    private static void SpiritualHammerHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        var items = creature.Character.Items;
        var hammer = items.FirstOrDefault(item => item.Type == 6 && item.NameIds[2] == 121);
        if (call.Removed && hammer is not null)
        {
            creature.Character.Items = [.. items.Where(item => !ReferenceEquals(item, hammer))];
        }
        else if (!call.Removed && hammer is null && items.Count < 16)
        {
            var added = new Item("", 6, [0, 6, 121], 1, 0, false, 0, false, 0, 0, 0, 0, SpiritualHammer, 0x80, null);
            creature.Character.Items = [.. items, added];
            engine.Messages.CreatureMessage(creature, CombatMessageText.GainsItem, true);
        }

        engine.Services.RecalcStats(creature);
    }
}
