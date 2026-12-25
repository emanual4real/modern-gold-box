using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using Krynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>CoK's own handlers that act on the creature hit or on those around the creature (effhndlr.pas).</summary>
// PORT DEFECT: where the source deals damage without setting GDVars.elementMask, it words the damage with whatever the last writer
// left; the port uses 0, the value cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
internal static class ChampionsDamageEffects
{
    public static void Register(ChampionsEffectEngine engine)
    {
        // EffWeakPoisonAttack (1435-1438) and EffSlightPoisonAttack (1871-1874).
        engine.Register(EffectKind.WeakPoisonAttack, (e, call) => e.PoisonTarget(call.Creature, 4));
        engine.Register(EffectKind.SlightPoisonAttack, (e, call) => e.PoisonTarget(call.Creature, 1));

        // EffParalyzingStrike (1832-1836): the hit does no damage, and paralyzes.
        engine.Register(EffectKind.ParalyzingStrike, (e, call) =>
        {
            e.State.CurrentDamage = 0;
            e.ParalyzeTarget(call.Creature, 100);
        });
        engine.Register(EffectKind.Disruption, Disruption);
        engine.Register(EffectKind.ZapAdjacentEnemy, ZapAdjacentEnemy);
        engine.Register(EffectKind.ExplodeOnEnd, ExplodeOnEnd);

        // EffDiseased (1064-1068).
        engine.Register(EffectKind.Disease, (e, call) =>
        {
            DiseaseStrength(e, call);
            DiseaseHitPoints(e, call);
        });
        engine.Register(EffectKind.DiseaseStrengthLoss, DiseaseStrength);
        engine.Register(EffectKind.DiseaseHitPointLoss, DiseaseHitPoints);
    }

    // EffDisruption (2086-2097): an undead target (kind flag $02) that can be turned is destroyed; any other undead takes twice the damage.
    // DECIDED (user, 2026-12-24, EH-4): each game keeps its own rule.
    // SOURCE DEFECT (C# requirement): the target is read without a nil check (2090); with none, nothing happens.
    private static void Disruption(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (ChampionsEffectEngine.TargetOf(call.Creature) is not { } target || (target.Character.Identity.CharacterType & 0x02) == 0)
        {
            return;
        }

        if (target.Character.Runtime.LevelUndead != 0)
        {
            engine.KillCreature(target, CreatureStatus.Gone, "is disrupted");
        }
        else
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffZapNearbyEnemy (1440-1469): the nearest creature of the other side next to it takes 2d6, and its actions end.
    private static void ZapAdjacentEnemy(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var creature = call.Creature;
        if (engine.Host.BuildTargetList(creature, 1).Skip(1).FirstOrDefault(other => other.Side != creature.Side) is not { } target)
        {
            return;
        }

        engine.Messages.CreatureMessage(target, "gets zapped!", true);
        engine.State.ElementMask = 0;
        engine.InflictNonWeaponDamage(target, engine.RollDamageDice(2, 6), 0, false);
        engine.Host.EndActions(creature);
    }

    // EffExplodeOnRemoval (1356-1380): when it ends the creature is gone, and everything that was next to it takes 3d6 and is stunned
    // unless it makes a type 4 save. Creatures waiting to explode then do.
    private static void ExplodeOnEnd(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (!call.Removed)
        {
            return;
        }

        var nearby = engine.Host.BuildTargetList(call.Creature, 1).Skip(1).ToList();
        engine.KillCreature(call.Creature, CreatureStatus.Gone, "explodes!");
        foreach (var target in nearby.Where(target => target.IsInPlay))
        {
            engine.State.ElementMask = 0;
            engine.InflictNonWeaponDamage(target, engine.RollDamageDice(3, 6), 0, false);
            if (!engine.Host.RollSavingThrow(target, 4, 0))
            {
                engine.Messages.CreatureMessage(target, "is stunned", true);
                ChampionsEffectEngine.Add(target, EffectKind.Stunned, 0, 255);
            }
        }

        engine.Session.ProcessExplosionQueue();
    }

    // EffDiseaseStrength (1245-1255): each hour a point of Strength; at 3 the creature is helpless.
    private static void DiseaseStrength(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var creature = call.Creature;
        if (!engine.AddEffectIfNoLock(creature, (byte)EffectKind.DiseaseStrengthLoss, call.Node?.Strength ?? 0, 60))
        {
            return;
        }

        var strength = creature.Character.Abilities[Ability.Strength];
        if (strength.Current > 3)
        {
            engine.Messages.CreatureMessage(creature, "is weakened", true);
            creature.Character.Abilities[Ability.Strength] = strength.With(edit => edit.Current--);
        }
        else
        {
            MakeHelpless(creature);
        }
    }

    // EffDiseaseHitPoints (1257-1268): every ten minutes a hit point; at 1 the creature is helpless.
    private static void DiseaseHitPoints(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var creature = call.Creature;
        if (!engine.AddEffectIfNoLock(creature, (byte)EffectKind.DiseaseHitPointLoss, call.Node?.Strength ?? 0, 10))
        {
            return;
        }

        if (creature.HitPoints > 1)
        {
            engine.State.ElementMask = 0;
            engine.InflictNonWeaponDamage(creature, 1, 0, false);
        }
        else
        {
            MakeHelpless(creature);
        }
    }

    private static void MakeHelpless(CombatantState creature)
    {
        if (!ChampionsEffectEngine.Has(creature, EffectKind.Helpless))
        {
            ChampionsEffectEngine.Add(creature, EffectKind.Helpless, 0, 255);
        }
    }
}
