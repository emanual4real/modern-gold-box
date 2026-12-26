using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>What <see cref="TerrainEffects"/> asks of the rest of the game.</summary>
public interface ITerrainEffectServices
{
    /// <summary>FxEngine.RollSavingThrow(creature, 0, modifier) with the modifier a byte (252 is -4).</summary>
    bool RollSavingThrow(RoundCreature creature, byte modifier);

    /// <summary>CharHlp.RemoveSpell: the memorized spell the creature loses.</summary>
    void RemoveSpell(RoundCreature creature, byte spell);

    /// <summary>CbtMap.ProbeDirection(creature, C_Dir.CENTER, ...).</summary>
    AiProbe ProbeOwnCells(RoundCreature creature);
}

/// <summary>
/// fxengine.pas (DKK) ConsiderTerrainEffects, lines 515-586: what a creature suffers for standing in a stinking cloud or a
/// cloudkill after it moves, over the <see cref="EffectEngine"/> (AddEffectWithMessage, the cough and helpless handlers,
/// KillCreature).
/// </summary>
// Unimplemented: the ScrollView to a creature in a cloud (fxengine.pas:529-530), and what the engine leaves out
// (see <see cref="EffectEngine"/>).
public sealed class TerrainEffects(ITerrainEffectServices services, CombatRolls rolls, EffectEngine engine)
{
    private const byte StinkingCough = 30;
    private const byte Helpless = 31;
    private const byte ImmunePoisonHold = 99;
    private const byte Poisoned = 55;

    /// <summary>
    /// FxEngine.ConsiderTerrainEffects(creature, terrain): the creature stands where it ended its step. A stinking cloud
    /// makes it cough or retch (unless undead, helpless or immune), a cloudkill kills it, or lets a creature of level 5 or 6 save.
    /// </summary>
    public void Consider(RoundCreature creature, byte terrain)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (!creature.Character.Enabled)
        {
            return;
        }

        var probe = services.ProbeOwnCells(creature);
        if (probe.StinkingCloud && terrain != 0 &&
            creature.Character.Combat.LevelUndead == 0 &&
            EffectEngine.Find(creature, Helpless) is null &&
            EffectEngine.Find(creature, ImmunePoisonHold) is null)
        {
            var saved = services.RollSavingThrow(creature, 0);
            if (saved)
            {
                engine.AddEffectWithMessage(creature, StinkingCough, (ushort)(rolls.Roll(1, 4) + 1), 255, false, false, saved,
                    CombatMessageText.StartsCoughing);
                if (EffectEngine.Find(creature, StinkingCough) is { } cough)
                {
                    engine.CallHandler(StinkingCough, creature, cough, false);
                    if (creature.SpellCast > 0)
                    {
                        engine.Messages.SpellLost(creature, CombatMessageText.LostSpell);
                        services.RemoveSpell(creature, creature.SpellCast);
                        CombatAi.EndActions(creature);
                    }
                }
            }
            else
            {
                engine.AddEffectWithMessage(creature, Helpless, (ushort)(rolls.Roll(1, 4) + 1), 255, false, false, saved,
                    CombatMessageText.ChokesFromNausea);
                if (EffectEngine.Find(creature, Helpless) is { } helpless)
                {
                    engine.CallHandler(Helpless, creature, helpless, false);
                }
            }
        }

        if (!probe.Cloudkill || !creature.Character.Enabled)
        {
            return;
        }

        var level = creature.Character.Progression.HighestLevel;
        var dies = level switch
        {
            >= 0 and <= 4 => true,
            5 => !services.RollSavingThrow(creature, 252),
            6 => !services.RollSavingThrow(creature, 0),
            _ => false,
        };
        if (dies)
        {
            // fxengine.pas:556-558, 564-566, 572-574.
            engine.Messages.CreatureMessage(creature, CombatMessageText.Poisoned, false);
            engine.Messages.Pause();
            EffectEngine.AddEffect(creature, Poisoned, 0, 255, false);
            engine.KillCreature(creature, CreatureStatus.Dead);
        }
    }
}
