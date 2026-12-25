using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The status condition handlers (effhndlr.pas, DKK): Silence, Weakened, Hasted, Slowed, Confusion, Berserk, Confused berserk,
/// Fear, Dragon fear, Smoke blinds and Ghoul paralysis.
/// </summary>
// Messages: silenced, confused, runs away, berserk, enraged, terrified, blinded by smoke and ages are printed through
// engine.Messages (effhndlr.pas:853-857, 1014-1027, 1055, 1436, 1502, 1713). Unimplemented: the pause after the confusion
// messages (ClearMessageWindow); CharHlp.RemoveSpell (the spell lists are not ported). Slowed and Hasted change GDVars.adjustedAttackRate and
// movementRate, which nothing reads until the MOVE_ATTACK_RATE condition (18) is called from the round start (CombatRoundStart).
// SOURCE DEFECT (C# requirement): the berserk, confused berserk and Confusion handlers take the creature GDVars.targetList[2], the
// nearest creature after itself; with no other creature in the arena the source reads a stale entry (effhndlr.pas:1498, 1728). C#
// has no such entry and leaves the creature's target and side as they were.
internal static class StatusEffectHandlers
{
    private const byte Silence = 21;
    private const byte Weakened = 29;
    private const byte Confused = 35;
    private const byte Hasted = 39;
    private const byte Slowed = 42;
    private const byte FrightenAdjacent = 72;
    private const byte Berserk = 77;
    private const byte ParalyzeNonElves = 88;
    private const byte ImmuneFear = 92;
    private const byte SmokeBlinds = 106;
    private const byte ConfusedBerserk = 107;
    private const byte BlindedBySmoke = 108;
    private const byte Fear = 111;
    private const byte AnimatedPlayer = 0xB3;
    private const byte AnimatedNpc = 0xB2;
    private const int PlayerSide = 0;

    // EffDancing (1165-1168): the armor class and rear armor class 4 worse (the shown values rise by 4), on every call, which
    // CharHlp.RecalcStats puts right again.
    private const byte Dancing = 57;

    public static void Register(EffectEngine engine)
    {
        engine.Register(Silence, SilenceHandler);
        engine.Register(Dancing, (_, call) => RollEffectHandlers.ChangeArmorClass(call.Creature, 4, 4));
        engine.Register(Weakened, WeakenedHandler);
        engine.Register(Confused, ConfusionHandler);
        engine.Register(Hasted, HastedHandler);
        engine.Register(Slowed, SlowedHandler);
        engine.Register(FrightenAdjacent, DragonFear);
        engine.Register(Berserk, BerserkHandler);
        engine.Register(ParalyzeNonElves, GhoulParalysis);
        engine.Register(SmokeBlinds, SmokeBlindsHandler);
        engine.Register(ConfusedBerserk, ConfusedBerserkHandler);
        engine.Register(Fear, FearHandler);
    }

    // EffSilence (846-862): in combat the creature can neither use items nor cast, and a spell it was casting is lost with its actions.
    private static void SilenceHandler(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        if (creature.CanUseItem)
        {
            engine.Messages.CreatureMessage(creature, CombatMessageText.Silenced, true);
        }
        creature.CanUseItem = false;
        creature.CanCast = false;
        if (creature.SpellCast > 0)
        {
            engine.Messages.CreatureMessage(creature, CombatMessageText.LostSpell, true);
            engine.Services.RemoveSpell(creature, creature.SpellCast);
            CombatAi.EndActions(creature);
        }
    }

    // EffWeakened (947-950): a quarter off the damage.
    private static void WeakenedHandler(EffectEngine engine, EffectCall call) =>
        engine.State.CurrentDamage = (byte)(engine.State.CurrentDamage - (engine.State.CurrentDamage / 4));

    // EffSlowed (1108-1115): half the attack rate and the movement; not on removal.
    private static void SlowedHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed)
        {
            engine.State.AdjustedAttackRate /= 2;
            engine.State.MovementRate /= 2;
        }
    }

    // EffHasted (1050-1062): twice the attack rate and the movement; the first time it ages the creature a year (bit $10 of the
    // strength marks it done). The rates are Bytes and wrap as in the source. Not on removal.
    private static void HastedHandler(EffectEngine engine, EffectCall call)
    {
        if (call.Removed)
        {
            return;
        }

        if (call.Node is { } node && (node.Strength & 0x10) == 0)
        {
            EffectEngine.ReplaceNode(call.Creature, node, node.With(_w => { _w.Strength = unchecked((byte)(node.Strength + 0x10)); }));
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Ages, true);
            var identity = call.Creature.Character.Identity;
            call.Creature.Character.Identity = identity.With(_w => { _w.Age = unchecked((ushort)(identity.Age + 1)); });
            engine.State.AgePassFlag = 1;
        }

        engine.State.AdjustedAttackRate = unchecked((byte)(engine.State.AdjustedAttackRate * 2));
        engine.State.MovementRate = unchecked((byte)(engine.State.MovementRate * 2));
    }

    // EffFear (1756-1765): when it ends, a creature the fear made an animated player is its own again and it stops panicking.
    private static void FearHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed)
        {
            return;
        }

        var creature = call.Creature;
        if (creature.Character.Identity.Npc == AnimatedPlayer)
        {
            creature.Character.Identity.Npc = 0;
            creature.Character.Combat.QuickFight = 0;
        }

        creature.Panicked = false;
    }

    // The creature GDVars.targetList[2] names: the nearest one after the creature itself.
    private static RoundCreature? Nearest(EffectEngine engine, RoundCreature creature)
    {
        var list = engine.Services.BuildTargetList(creature, 255);
        return list.Count > 1 ? list[1] : null;
    }

    private static void GoQuickFight(RoundCreature creature)
    {
        var identity = creature.Character.Identity;
        var npc = identity.Npc <= 0x7F || identity.Npc == AnimatedPlayer ? AnimatedPlayer : AnimatedNpc;
        creature.Character.Identity = identity.With(_w => { _w.Npc = npc; });
        creature.Character.Combat.QuickFight = 1;
    }

    private static void FightTheNearest(EffectEngine engine, RoundCreature creature)
    {
        creature.Target = null;
        if (Nearest(engine, creature) is { } other)
        {
            creature.Target = other;
            creature.Character.Combat.Side = (sbyte)(other.Character.Combat.Side ^ 1);
        }
    }

    // EffBerserk (1486-1511): the creature fights on its own, against the nearest creature and for the other side from it; in
    // combat it cannot cast. When it ends the creature is the player's again.
    private static void BerserkHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        if (!call.Removed)
        {
            GoQuickFight(creature);
            if (engine.Combat.InCombat)
            {
                FightTheNearest(engine, creature);
                creature.CanCast = false;
                engine.Messages.CreatureMessage(creature, CombatMessageText.Berserk, true);
            }

            return;
        }

        var identity = creature.Character.Identity;
        var combat = creature.Character.Combat.With(_w => { _w.Side = PlayerSide; });
        if (identity.Npc == AnimatedPlayer)
        {
            identity = identity.With(_w => { _w.Npc = 0; });
            combat = combat.With(_w => { _w.QuickFight = 0; });
        }

        creature.Character.Identity = identity;
        creature.Character.Combat = combat;
    }

    // EffConfusedBerserk (1717-1736): in combat as Berserk (but it may cast); otherwise, and when it ends, the creature goes back
    // to the side in the effect's strength.
    private static void ConfusedBerserkHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        if (!call.Removed && engine.Combat.InCombat)
        {
            GoQuickFight(creature);
            FightTheNearest(engine, creature);
            return;
        }

        var identity = creature.Character.Identity;
        if (identity.Npc == AnimatedPlayer)
        {
            identity = identity.With(_w => { _w.Npc = 0; });
        }

        creature.Character.Identity = identity;
        creature.Character.Combat.Side = (sbyte)(call.Node?.Strength ?? 0);
    }

    // EffConfusion (1000-1034): in combat, d100: 1-10 the creature panics and flees (the confusion ends and fear, 10 minutes, takes
    // hold); 11-60 it loses its actions; 61-80 it goes berserk for a minute on its own side; 81-100 nothing. Then a type 4 save
    // at -2 ends the confusion.
    private static void ConfusionHandler(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        var roll = engine.Roll(1, 100);
        if (roll <= 10)
        {
            engine.RemoveEffect(creature, Confused);
            creature.Panicked = true;
            var identity = creature.Character.Identity;
            creature.Character.Identity = identity.Npc <= 0x7F ? identity.With(_w => { _w.Npc = AnimatedPlayer; }) : identity;
            creature.Character.Combat.QuickFight = 1;
            creature.Target = null;
            engine.AddEffectWithMessage(creature, Fear, 10, 0, true, true, false, CombatMessageText.RunsAway);
        }
        else if (roll <= 60)
        {
            engine.Messages.NameAnimation(creature, true, CombatMessageText.Confused);
            CombatAi.EndActions(creature);
        }
        else if (roll <= 80)
        {
            engine.AddEffectWithMessage(creature, Berserk, 1, (byte)creature.Character.Combat.Side, true, true, false, CombatMessageText.Berserk);
            engine.CallHandler(Berserk, creature, null, false);
        }
        else
        {
            engine.Messages.NameAnimation(creature, true, CombatMessageText.Enraged);
        }

        if (engine.Services.RollSavingThrow(creature, 4, 254))
        {
            engine.RemoveEffect(creature, Confused);
        }
    }

    // EffDragonFear (1424-1446): every adjacent creature of the other side without fear immunity makes a type 4 save or is
    // terrified: it flees for the rest of the fight.
    private static void DragonFear(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        foreach (var target in engine.Services.BuildTargetList(creature, 1).Skip(1))
        {
            if (target.Character.Combat.Side == creature.Character.Combat.Side ||
                EffectEngine.Find(target, ImmuneFear) is not null ||
                engine.Services.RollSavingThrow(target, 4, 0))
            {
                continue;
            }

            engine.AddEffectWithMessage(target, Fear, 0, 0, true, true, false, CombatMessageText.Terrified);
            if (EffectEngine.Find(target, Fear) is not null)
            {
                var identity = target.Character.Identity;
                target.Character.Identity = identity.Npc <= 0x7F ? identity.With(_w => { _w.Npc = AnimatedPlayer; }) : identity;
                target.Character.Combat.QuickFight = 1;
                target.Target = null;
                target.Panicked = true;
            }
        }
    }

    // EffSmokeBlinds (1686-1715): the adjacent creature of the other side, not already blinded, that hits hardest (THAC0 plus its
    // attacks left times a die average and modifier of its first attack) is blinded by smoke unless it makes a type 3 save.
    private static void SmokeBlindsHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        var bestScore = 0;
        RoundCreature? best = null;
        foreach (var target in engine.Services.BuildTargetList(creature, 1).Skip(1))
        {
            if (target.Character.Combat.Side == creature.Character.Combat.Side ||
                EffectEngine.Find(target, BlindedBySmoke) is not null)
            {
                continue;
            }

            var first = target.Character.Combat.Current[0];
            var score = target.Character.Combat.AdjustedThac0 + (target.AttacksLeft1 * ((6 * first.Rolls) + first.Modifier));
            if (score > bestScore)
            {
                bestScore = score;
                best = target;
            }
        }

        if (best is not null)
        {
            var saved = engine.Services.RollSavingThrow(best, 3, 0);
            engine.AddEffectWithMessage(best, BlindedBySmoke, 0, 0, true, true, saved, CombatMessageText.BlindedBySmoke);
        }
    }

    // EffGhoulPara (1572-1576): a hit that paralyzes a target that is not an elf (race above Qualinesti elf).
    private static void GhoulParalysis(EffectEngine engine, EffectCall call)
    {
        if (call.Creature.Target is { } target && target.Character.Identity.Race > Race.QualinestiElf)
        {
            DamageEffectHandlers.ParalyzeTarget(engine, call.Creature, 100);
        }
    }
}
