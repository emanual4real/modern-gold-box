using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The status handlers only DKK has: Weakened, Dancing and Smoke blinds (effhndlr.pas, DKK).</summary>
internal static class StatusEffectHandlers
{
    private const byte Weakened = 29;
    private const byte SmokeBlinds = 106;
    private const byte BlindedBySmoke = 108;

    // EffDancing (1165-1168): the armor class and rear armor class 4 worse (the shown values rise by 4), on every call, which
    // CharHlp.RecalcStats puts right again.
    private const byte Dancing = 57;

    public static void Register(EffectEngine engine)
    {
        engine.Register(Dancing, (_, call) => EffectEngine.ChangeArmorClass(call.Creature, 4, 4));
        engine.Register(Weakened, WeakenedHandler);
        engine.Register(SmokeBlinds, SmokeBlindsHandler);
    }

    // EffWeakened (947-950): a quarter off the damage.
    private static void WeakenedHandler(EffectEngine engine, EffectCall call) =>
        engine.State.CurrentDamage = (byte)(engine.State.CurrentDamage - (engine.State.CurrentDamage / 4));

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
}
