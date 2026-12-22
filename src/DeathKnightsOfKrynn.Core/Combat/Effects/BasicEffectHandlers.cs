using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The effect handlers ported so far (effhndlr.pas, DKK): EffHelpless 669-675, EffEndActions 677-683, EffBless 695-699,
/// EffCharm 782-803 and EffCoughing 952-964. The rest of the 119 are not.
/// </summary>
internal static class BasicEffectHandlers
{
    private const byte Bless = 1;
    private const byte Charm = 11;
    private const byte Befuddled = 27;
    private const byte StinkingCough = 30;
    private const byte Helpless = 31;
    private const byte Held = 52;
    private const byte Sleep = 53;
    private const byte AnimatedPlayer = 0xB3;

    public static void Register(EffectEngine engine)
    {
        engine.Register(Bless, BlessHandler);
        engine.Register(Charm, CharmHandler);
        engine.Register(Befuddled, EndActions);
        engine.Register(StinkingCough, Cough);
        engine.Register(Helpless, EndActions);
        engine.Register(Held, EndActions);
        engine.Register(Sleep, EndActions);
    }

    // EffBless: 5 more morale and 1 more on the attack roll.
    private static void BlessHandler(EffectEngine engine, EffectCall call)
    {
        engine.State.MoraleValue = unchecked((byte)(engine.State.MoraleValue + 5));
        engine.Combat.CurrentAttackRoll++;
    }

    // EffHelpless, EffEndActions: the creature's actions for the round end.
    private static void EndActions(EffectEngine engine, EffectCall call) => CombatAi.EndActions(call.Creature);

    // EffCoughing, in combat: no items and no casting, the statistics worked out again, 2 worse armor class front and rear.
    // Unimplemented: the message and the redraw of the creature's information.
    private static void Cough(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        creature.CanUseItem = false;
        creature.CanCast = false;
        engine.Services.RecalcStats(creature);
        creature.Character = creature.Character with
        {
            Combat = creature.Character.Combat with
            {
                FrontArmorClass = creature.Character.Combat.FrontArmorClass + 2,
                RearArmorClass = creature.Character.Combat.RearArmorClass + 2,
            },
        };
    }

    // EffCharm: when it takes hold the creature changes sides (the old side is kept in bit $40 of the strength, the taken-hold
    // mark in $20) and goes on quick-fight, an ordinary creature becoming an animated player; its morale is 100. When it ends
    // the creature goes back. CharHlp.CountTeams is not needed: the teams are counted when asked.
    private static void CharmHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        if (call.Node is not { } node)
        {
            return;
        }

        if (call.Removed)
        {
            var identity = creature.Character.Identity;
            var combat = creature.Character.Combat with { Side = (sbyte)((node.Strength & 0x40) / 0x40) };
            if (identity.Npc == AnimatedPlayer)
            {
                identity = identity with { Npc = 0 };
                combat = combat with { QuickFight = 0 };
            }

            creature.Character = creature.Character with { Identity = identity, Combat = combat };
            return;
        }

        if ((node.Strength & 0x20) == 0)
        {
            var strength = unchecked((byte)(node.Strength + 0x20 + creature.Character.Combat.Side * 0x40));
            var replaced = node with { Strength = strength };
            var effects = creature.Character.Effects.Select(effect => ReferenceEquals(effect, node) ? replaced : effect).ToList();
            var identity = creature.Character.Identity;
            if (identity.Npc <= 0x7F)
            {
                identity = identity with { Npc = AnimatedPlayer };
            }

            creature.Character = creature.Character with
            {
                Effects = effects,
                Identity = identity,
                Combat = creature.Character.Combat with { Side = (sbyte)(strength / 0x80), QuickFight = 1 },
            };
            creature.Target = null;
        }

        engine.State.MoraleValue = 100;
    }
}
