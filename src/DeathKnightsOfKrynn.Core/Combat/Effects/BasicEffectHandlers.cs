using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The effect handlers ported so far (effhndlr.pas, DKK): EffInvisible 915, EffInvisibleByFlag 966, EffBlinking 1042, EffHelpless 669-675, EffEndActions 677-683, EffBless 695-699,
/// EffCharm 782-803 and EffCoughing 952-964. The rest of the 119 are not.
/// </summary>
internal static class BasicEffectHandlers
{
    private const byte Bless = 1;
    private const byte Invisible = 25;
    private const byte InvisibleByFlag = 32;
    private const byte Blinking = 37;
    private const byte SeeInvisible = 24;
    private const byte InvisibleFlag = 0x40;
    private const byte Charm = 11;
    private const byte Entangled = 6;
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
        // effhndlr.pas:1846: ENTANGLED has EffEndActions, as Befuddled, Helpless, Held and Sleep do.
        engine.Register(Entangled, EndActions);
        engine.Register(Befuddled, EndActions);
        engine.Register(Invisible, InvisibleHandler);
        engine.Register(InvisibleByFlag, InvisibleByFlagHandler);
        engine.Register(Blinking, BlinkingHandler);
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

    // EffInvisible (915-923): unless the current character (the attacker) sees invisible, the creature may not be targeted and
    // the attack roll loses 4. Not on removal.
    private static void InvisibleHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed && !(engine.State.CurrentCreature is { } viewer && EffectEngine.Find(viewer, SeeInvisible) is not null))
        {
            engine.State.TargetRefused = true;
            engine.Combat.CurrentAttackRoll -= 4;
        }
    }

    // EffInvisibleByFlag (966-974): a creature whose type flags hold the invisible bit ($40).
    // SOURCE DEFECT: the header comment (effhndlr.pas:172-176) says an attacker that does not see invisible cannot target it,
    // but the code asks whether the creature itself (the target) has SEE_INVISIBLE (line 970), not the current character as
    // EffInvisible does. The port keeps the code.
    private static void InvisibleByFlagHandler(EffectEngine engine, EffectCall call)
    {
        var creature = call.Creature;
        if (!call.Removed && (creature.Character.Identity.TypeFlags & InvisibleFlag) != 0 &&
            EffectEngine.Find(creature, SeeInvisible) is null)
        {
            engine.State.TargetRefused = true;
            engine.Combat.CurrentAttackRoll -= 4;
        }
    }

    // EffBlinking (1042-1048): in combat, a creature that has used its initiative cannot be targeted, and any attack on it
    // rolls -1.
    private static void BlinkingHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Initiative == 0)
        {
            engine.State.TargetRefused = true;
            engine.Combat.CurrentAttackRoll = -1;
        }
    }

    // EffHelpless, EffEndActions: the creature's actions for the round end.
    private static void EndActions(EffectEngine engine, EffectCall call) => CombatAi.EndActions(call.Creature);

    // EffCoughing, in combat: no items and no casting, the statistics worked out again, 2 worse armor class front and rear.
    // The "is coughing" message is printed (effhndlr.pas:956). Unimplemented: the redraw of the creature's information.
    private static void Cough(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        if (creature.CanUseItem)
        {
            engine.Messages.CreatureMessage(creature, CombatMessageText.Coughing, true);
        }
        creature.CanUseItem = false;
        creature.CanCast = false;
        engine.Services.RecalcStats(creature);
        creature.Character.Combat.FrontArmorClass = creature.Character.Combat.FrontArmorClass + 2;
        creature.Character.Combat.RearArmorClass = creature.Character.Combat.RearArmorClass + 2;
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
            var combat = creature.Character.Combat.With(_w => { _w.Side = (sbyte)((node.Strength & 0x40) / 0x40); });
            if (identity.Npc == AnimatedPlayer)
            {
                identity = identity.With(_w => { _w.Npc = 0; });
                combat = combat.With(_w => { _w.QuickFight = 0; });
            }

            creature.Character.Identity = identity;
            creature.Character.Combat = combat;
            return;
        }

        if ((node.Strength & 0x20) == 0)
        {
            var strength = unchecked((byte)(node.Strength + 0x20 + creature.Character.Combat.Side * 0x40));
            var replaced = node.With(_w => { _w.Strength = strength; });
            var effects = creature.Character.Effects.Select(effect => ReferenceEquals(effect, node) ? replaced : effect).ToList();
            var identity = creature.Character.Identity;
            if (identity.Npc <= 0x7F)
            {
                identity = identity.With(_w => { _w.Npc = AnimatedPlayer; });
            }

            creature.Character.Effects = effects;
            creature.Character.Identity = identity;
            creature.Character.Combat.Side = (sbyte)(strength / 0x80);
            creature.Character.Combat.QuickFight = 1;
            creature.Target = null;
        }

        engine.State.MoraleValue = 100;
    }
}
