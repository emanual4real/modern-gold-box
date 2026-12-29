using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>The shared handlers of spell effects that fight for, shield or arm a creature (effhndlr.pas of both games).</summary>
internal static class SpellEffects
{
    public static void Register<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.Register((byte)EffectKind.Snakes, SticksToSnakes);
        engine.Register((byte)EffectKind.SpiritualHammer, SpiritualHammer);
        engine.Register((byte)EffectKind.MirrorImage, MirrorImage);

        // EffMinorGlobe (CoK 1402-1406, DKK 1199-1203).
        engine.Register((byte)EffectKind.MinorGlobe, (e, _) => e.CancelSpellBelow(4));
        engine.Register((byte)EffectKind.ReflectSpell, ReflectSpell);
        engine.Register((byte)EffectKind.DispellingEvil, DispellingEvil);
        engine.Register((byte)EffectKind.DispelEvil, DispelEvilTouch);
    }

    // DECIDED (user, 2026-12-24, MG-1): Dispel Evil is DKK's in both games. CoK's spell is empty (magic.pas:2061) and has neither
    // effect.
    // EffDispelEvil (effhndlr.pas:726-730, DKK), for the effect Dispelling evil: 7 off the attack roll against an attacker of the evil
    // kind ($01). The current character is the attacker, not the creature with the effect.
    private static void DispellingEvil<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!call.Removed && engine.State.CurrentCreature is { } attacker && (attacker.TypeFlags & 0x01) != 0)
        {
            engine.CurrentAttackRoll -= 7;
        }
    }

    // EffDispelEvilTouch (effhndlr.pas:984-998, DKK): in combat, a touch on a target of the evil kind that fails a type 4 save sends
    // it away (status Gone) and spends both dispel effects.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (987-989); C# does nothing for a creature with none.
    private static void DispelEvilTouch<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (call.Removed || !engine.InCombat || GoldBoxEffectEngine<T>.TargetOf(call.Creature) is not { } target)
        {
            return;
        }

        if ((target.TypeFlags & 0x01) != 0 && !engine.Host.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Gone, engine.Texts.Dispelled);
            engine.RemoveEffect(call.Creature, (byte)EffectKind.DispellingEvil);
            engine.RemoveEffect(call.Creature, (byte)EffectKind.DispelEvil);
        }
        else
        {
            engine.Messages.CreatureMessage(target, engine.Texts.ResistsDispelEvil, true);
            engine.Messages.Pause();
        }
    }

    // EffSticksToSnakes (CoK 767-782, DKK 711-724): the snakes fight in place of the creature's attacks: each round they use up its
    // attacks left from their strength (the number of snakes), and when none are left the effect ends. Its actions end.
    private static void SticksToSnakes<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var creature = call.Creature;
        var amount = unchecked((byte)(creature.AttacksLeft1 + creature.AttacksLeft2));
        if (call.Node is { } node && node.Strength > amount)
        {
            RollEffects.SetStrength(engine, creature, node, node.Strength - amount);
        }
        else
        {
            engine.RemoveEffect(creature, (byte)EffectKind.Snakes);
        }

        engine.Messages.NameAnimation(creature, true, engine.Texts.FightingSnakes);
        engine.Host.EndActions(creature);
    }

    // EffSpiritualHammer (CoK 937-983, DKK 874-913): removing the effect takes away the creature's first hammer. Adding it gives one
    // unless the creature has it or already carries 16 items. The statistics are worked out again either way.
    // SOURCE DEFECT: both sources (DKK 896-905) look for the new hammer in the item list, but the loop steps on to the next item after
    // the match before it ends; the new hammer is appended last, so the search ends on nothing and the hammer is never readied, although
    // the source means to ready it when the weapon hand is empty. Kept as written.
    private static void SpiritualHammer<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var creature = call.Creature;
        if (call.Removed)
        {
            engine.Host.RemoveSpiritualHammer(creature);
        }
        else if (!engine.Host.HasSpiritualHammer(creature) && engine.Host.GiveSpiritualHammer(creature))
        {
            engine.Messages.CreatureMessage(creature, engine.Texts.GainsItem, true);
        }

        engine.Host.RecalcStats(creature);
    }

    // EffMirrorImage (CoK 1004-1014, DKK 935-945): an attack that rolls above 1 on d(strength div 16 + 1) strikes an image: it is
    // cancelled and an image goes, and with the last one the effect ends. A spell aimed at an area never strikes an image.
    // DECIDED (user, 2026-12-29): both sources keep the images in the high nibble but take only 1 off the strength (the casting
    // level's nibble) for each one struck, so images go unevenly and the last never does; an image struck takes 16, in both games.
    private static void MirrorImage<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (call.Node is not { } node ||
            engine.Roll(1, (byte)((node.Strength / 0x10) + 1)) <= 1 ||
            (engine.State.CurrentSpellIndex != 0 && engine.State.AreaSpellActive != 0))
        {
            return;
        }

        engine.NullifyAttack(0);
        engine.Messages.CreatureMessage(call.Creature, engine.Texts.LostImage, true);
        // A roll above 1 means there was an image, so the strength is at least 16.
        var strength = (byte)(node.Strength - 0x10);
        RollEffects.SetStrength(engine, call.Creature, node, strength);
        if (strength < 0x10)
        {
            engine.RemoveEffect(call.Creature, (byte)EffectKind.MirrorImage);
        }
    }

    // EffReflectSpell (CoK 1579-1597, DKK 1404-1422): a spell whose targeting is above 14 is always turned back on its caster, and one
    // below 8 one time in ten. The spell's targets that were the creature become the caster, the spell is aimed at the caster's cell,
    // and the creature the remaining effects (and the caller) act on is the caster.
    // SOURCE DEFECT (C# requirement): both sources index the spell table by the current spell, which is 0 when no spell is being cast
    // (outside the table). No spell is reflected then. The d10 is still rolled first, as the Pascal does.
    // Unimplemented: the moving icon (CharHlp.BuildIconFacings, CombatAnimateMovingIcon).
    private static void ReflectSpell<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var roll = engine.Roll(1, 10);
        if (engine.Host.Spell(engine.State.CurrentSpellIndex) is not { } spell ||
            engine.State.CurrentCreature is not { } caster ||
            !((roll == 1 && spell.Targeting < 8) || spell.Targeting > 14))
        {
            return;
        }

        engine.Messages.CreatureMessage(call.Creature, engine.Texts.ReflectsSpell, false);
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
