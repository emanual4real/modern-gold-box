using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>
/// The shared handlers of a creature's condition: helpless, silenced, coughing, charmed, confused, berserk, afraid, hasted and slowed
/// (effhndlr.pas of both games).
/// </summary>
// Unimplemented: the redraw of the current creature's information when it coughs (the screen draws it at each turn).
// SOURCE DEFECT (C# requirement): the berserk and confused berserk handlers take the creature targetList[2], the nearest after the
// creature itself; with no other creature in the arena both sources read a stale entry (CoK effhndlr.pas:1717-1745, 1997-2019; DKK
// 1498, 1728). C# has no such entry and leaves the creature without a target and its side as it was.
internal static class StatusEffects
{
    private const byte AnimatedPlayer = 0xB3;
    private const byte AnimatedNpc = 0xB2;
    private const byte LastPlayerNpc = 0x7F;
    private const byte Berserk = (byte)EffectKind.Berserk;
    private const byte Confused = (byte)EffectKind.Confused;
    private const byte Fear = (byte)EffectKind.Fear;

    public static void Register<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        // EffHelpless (CoK 734-740, DKK 669-675) and EffEndActions (CoK 1989-1995, DKK 677-683).
        engine.Register((byte)EffectKind.Feebleminded, Feeblemind);
        engine.Register((byte)EffectKind.Entangled, EndActions);
        engine.Register((byte)EffectKind.Befuddled, EndActions);
        engine.Register((byte)EffectKind.Helpless, EndActions);
        engine.Register((byte)EffectKind.Held, EndActions);
        engine.Register((byte)EffectKind.Sleep, EndActions);
        engine.Register((byte)EffectKind.Silence, Silence);
        engine.Register((byte)EffectKind.StinkingCough, Coughing);
        engine.Register((byte)EffectKind.Charm, Charm);
        engine.Register(Confused, Confusion);
        engine.Register(Berserk, BerserkHandler);
        engine.Register((byte)EffectKind.Effect107, ConfusedBerserk);
        engine.Register(Fear, FearHandler);
        engine.Register((byte)EffectKind.FrightenAdjacent, FrightenAdjacent);
        engine.Register((byte)EffectKind.EvilStench, EvilStench);
        engine.Register((byte)EffectKind.Hasted, Hasted);
        engine.Register((byte)EffectKind.Slowed, Slowed);
    }

    private static void EndActions<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject => engine.Host.EndActions(call.Creature);

    // EffSilence (CoK 916-922, DKK 846-862): in combat the creature can neither use items nor cast.
    // DECIDED (user, 2026-12-24, EH-1): DKK's rule in both games: a spell it was casting is lost with its actions.
    private static void Silence<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!engine.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        StopItemsAndCasting(engine, creature, engine.Texts.Silenced);
        if (creature.SpellCast > 0)
        {
            engine.Messages.SpellLost(creature, engine.Texts.LostSpell);
            engine.Host.RemoveSpell(creature, creature.SpellCast);
            engine.Host.EndActions(creature);
        }
    }

    // EffCoughing (CoK 1021-1035, DKK 952-964), in combat: no items and no casting, and the statistics worked out again.
    // DECIDED (user, 2026-12-24, EH-3): DKK's rule in both games: 2 worse armor class front and rear.
    private static void Coughing<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!engine.InCombat)
        {
            return;
        }

        StopItemsAndCasting(engine, call.Creature, engine.Texts.Coughing);
        engine.Host.RecalcStats(call.Creature);
        GoldBoxEffectEngine<T>.ChangeArmorClass(call.Creature, 2, 2);
    }

    // DECIDED (user, 2026-12-25): DQK's Feeblemind (fxcombat.c:242-262, DQK) in CoK and DKK, which have no handler for it (CoK's
    // effect 68 explodes a downed creature; DKK's EffNone). In a fight, Intelligence and Wisdom become 3, the creature cannot
    // cast, a spell it is casting is lost and so are the slots waiting for rest. It lasts until a Heal.
    private static void Feeblemind<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!engine.InCombat || call.Removed)
        {
            return;
        }

        var creature = call.Creature;
        engine.RecalcAbility(creature, 1);
        engine.RecalcAbility(creature, 2);
        engine.Messages.CreatureMessage(creature, "loses intellect", true);
        creature.CanCast = false;
        if (creature.SpellCast > 0)
        {
            engine.Messages.SpellLost(creature, engine.Texts.LostSpell);
            engine.Host.RemoveSpell(creature, creature.SpellCast);
            creature.SpellCast = 0;
        }

        creature.ForgetPendingSpells();
    }

    private static void StopItemsAndCasting<T>(GoldBoxEffectEngine<T> engine, T creature, string message)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (creature.CanUseItem)
        {
            engine.Messages.CreatureMessage(creature, message, true);
        }

        creature.CanUseItem = false;
        creature.CanCast = false;
    }

    // EffCharm (CoK 835-856, DKK 782-803): when it takes hold the creature changes sides (the old side is kept in bit $40 of the
    // strength, the taken-hold mark in $20) and goes on quick-fight, an ordinary creature becoming an animated player; its morale is
    // 100. When it ends the creature goes back. CharHlp.CountTeams is not needed: the teams are counted when asked.
    private static void Charm<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var creature = call.Creature;
        if (call.Node is not { } node)
        {
            return;
        }

        if (call.Removed)
        {
            creature.Side = (CombatSide)((node.Strength & 0x40) / 0x40);
            GiveBackToPlayer(creature);
            return;
        }

        if ((node.Strength & 0x20) == 0)
        {
            var strength = unchecked((byte)(node.Strength + 0x20 + ((int)creature.Side * 0x40)));
            RollEffects.SetStrength(engine, creature, node, strength);
            creature.Side = (CombatSide)(strength / 0x80);
            LetComputerPlay(creature);
        }

        engine.State.MoraleValue = 100;
    }

    // EffConfusion (CoK 1070-1108, DKK 1000-1034): in combat, d100: 1-10 the creature panics and flees (the confusion ends and fear, 10
    // minutes, takes hold); 11-60 it loses its actions; 61-80 it goes berserk for a minute on its own side; 81-100 nothing. Then a type
    // 4 save at -2 ends the confusion.
    private static void Confusion<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!engine.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        switch (engine.Roll(1, 100))
        {
            case <= 10:
                engine.RemoveEffect(creature, Confused);
                creature.Panicked = true;
                LetComputerPlay(creature);
                engine.AddEffectWithMessage(creature, Fear, 10, 0, true, true, false, engine.Texts.RunsAway);
                break;
            case <= 60:
                engine.Messages.NameAnimation(creature, true, engine.Texts.Confused);
                engine.Messages.ClearWindow();
                engine.Host.EndActions(creature);
                break;
            case <= 80:
                engine.AddEffectWithMessage(creature, Berserk, 1, (byte)creature.Side, true, true, false, engine.Texts.Berserk);
                engine.CallHandler(Berserk, creature, null, false);
                break;
            default:
                engine.Messages.NameAnimation(creature, true, engine.Texts.Enraged);
                engine.Messages.ClearWindow();
                break;
        }

        if (engine.Host.RollSavingThrow(creature, 4, 254))
        {
            engine.RemoveEffect(creature, Confused);
        }
    }

    // EffBerserk (CoK 1717-1745, DKK 1486-1511): the creature fights on its own, against the nearest creature and for the other side
    // from it; in combat it cannot cast. When it ends the creature is the player's again.
    private static void BerserkHandler<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var creature = call.Creature;
        if (call.Removed)
        {
            GiveBackToPlayer(creature);
            creature.Side = CombatSide.Player;
            return;
        }

        GoBerserk(creature);
        if (engine.InCombat)
        {
            FightTheNearest(engine, creature);
            creature.CanCast = false;
            engine.Messages.CreatureMessage(creature, engine.Texts.Berserk, true);
        }
    }

    // EffConfusedBerserk (CoK 1997-2019, DKK 1717-1736): in combat as Berserk (but it may cast); otherwise, and when it ends, the
    // creature goes back to the side in the effect's strength.
    private static void ConfusedBerserk<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var creature = call.Creature;
        if (!call.Removed && engine.InCombat)
        {
            GoBerserk(creature);
            FightTheNearest(engine, creature);
            return;
        }

        // The source leaves quick-fight on here, unlike the end of Berserk.
        if (creature.Npc == AnimatedPlayer)
        {
            creature.Npc = 0;
        }

        creature.Side = (CombatSide)(call.Node?.Strength ?? 0);
    }

    // EffFear (CoK 2037-2046, DKK 1756-1765): when it ends, a creature the fear made an animated player is its own again and it stops
    // panicking.
    private static void FearHandler<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (call.Removed)
        {
            GiveBackToPlayer(call.Creature);
            call.Creature.Panicked = false;
        }
    }

    // EffDragonFear (CoK 1599-1622, DKK 1424-1446): every adjacent creature of the other side without fear immunity makes a type 4 save
    // or is terrified: it flees for the rest of the fight.
    private static void FrightenAdjacent<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        foreach (var target in AdjacentEnemies(engine, call.Creature))
        {
            if (EffectEngine<T>.Find(target, (byte)EffectKind.ImmuneFear) is not null || engine.Host.RollSavingThrow(target, 4, 0))
            {
                continue;
            }

            engine.AddEffectWithMessage(target, Fear, 0, 0, true, true, false, engine.Texts.Terrified);
            if (EffectEngine<T>.Find(target, Fear) is not null)
            {
                LetComputerPlay(target);
                target.Panicked = true;
            }
        }
    }

    // EffEvilStench (CoK 1747-1765, DKK 1513-1530): every adjacent creature of the other side that fails a type 4 save and has no stench
    // penalty yet is affected.
    // SOURCE DEFECT: both sources add the penalty (effect 118) to the creature with the stench, not to the affected target (DKK 1527),
    // though the message names the target; the port keeps that.
    private static void EvilStench<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        const byte Penalty = (byte)EffectKind.EvilStenchPenalty;
        engine.Messages.CreatureMessage(call.Creature, engine.Texts.EvilStench, false);
        foreach (var target in AdjacentEnemies(engine, call.Creature))
        {
            if (!engine.Host.RollSavingThrow(target, 4, 0) && EffectEngine<T>.Find(target, Penalty) is null)
            {
                engine.Messages.NameAnimation(target, true, engine.Texts.AffectedByStench);
                EffectEngine<T>.AddEffect(call.Creature, Penalty, 0, 255, false);
            }
        }
    }

    // EffHasted (CoK 1124-1132, DKK 1050-1062): twice the attack rate and the movement; the first time it ages the creature a year (bit
    // $10 of the strength marks it done). The rates are Bytes and wrap. CoK doubles one multiplier for both rates.
    private static void Hasted<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (call.Removed)
        {
            return;
        }

        if (call.Node is { } node && (node.Strength & 0x10) == 0)
        {
            RollEffects.SetStrength(engine, call.Creature, node, node.Strength + 0x10);
            engine.Messages.CreatureMessage(call.Creature, engine.Texts.Ages, true);
            call.Creature.Age = unchecked((ushort)(call.Creature.Age + 1));

            // DKK (1057): Combat.AgingDeaths reads it, in both games (CB-10).
            engine.State.AgePassFlag = 1;
            call.Creature.AgedSinceFight = true;
        }

        engine.State.AdjustedAttackRate = unchecked((byte)(engine.State.AdjustedAttackRate * 2));
        engine.State.MovementRate = unchecked((byte)(engine.State.MovementRate * 2));
    }

    // EffSlow (CoK 1240-1243), EffSlowed (DKK 1108-1115): half the attack rate and the movement; not on removal.
    private static void Slowed<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!call.Removed)
        {
            engine.State.AdjustedAttackRate /= 2;
            engine.State.MovementRate /= 2;
        }
    }

    private static IEnumerable<T> AdjacentEnemies<T>(GoldBoxEffectEngine<T> engine, T creature)
        where T : CombatCreature, IGoldBoxEffectSubject =>
        engine.Host.BuildTargetList(creature, 1).Skip(1).Where(target => target.Side != creature.Side);

    private static void LetComputerPlay<T>(T creature)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        creature.QuickFight = true;
        if (creature.Npc <= LastPlayerNpc)
        {
            creature.Npc = AnimatedPlayer;
        }

        creature.Target = null;
    }

    private static void GiveBackToPlayer<T>(T creature)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (creature.Npc == AnimatedPlayer)
        {
            creature.Npc = 0;
            creature.QuickFight = false;
        }
    }

    private static void GoBerserk<T>(T creature)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        creature.QuickFight = true;
        creature.Npc = creature.Npc is <= LastPlayerNpc or AnimatedPlayer ? AnimatedPlayer : AnimatedNpc;
    }

    private static void FightTheNearest<T>(GoldBoxEffectEngine<T> engine, T creature)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        creature.Target = null;
        if (engine.Host.BuildTargetList(creature, 255) is { Count: > 1 } list)
        {
            creature.Target = list[1];
            creature.Side = (CombatSide)((int)list[1].Side ^ 1);
        }
    }
}
