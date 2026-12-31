using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Combat;

/// <summary>What <see cref="TerrainEffects{TCreature}"/> asks of the rest of the game.</summary>
public interface ITerrainEffectServices<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>FxEngine.RollSavingThrow(creature, 0, modifier) with the modifier a byte (252 is -4).</summary>
    bool RollSavingThrow(TCreature creature, byte modifier);

    /// <summary>CharHlp.RemoveSpell: the memorized spell the creature loses.</summary>
    void RemoveSpell(TCreature creature, byte spell);

    /// <summary>CbtMap.ProbeDirection(creature, C_Dir.CENTER, ...).</summary>
    AiProbe ProbeOwnCells(TCreature creature);

    /// <summary>The creature's undead level, 0 for the living.</summary>
    byte UndeadLevel(TCreature creature);

    /// <summary>
    /// The creature that stands in as the current one while a stinking cloud puts its effect on <paramref name="creature"/>: CoK's
    /// cloud caster (fxengine.pas:523-526). Null leaves the current creature alone, as DKK does.
    /// </summary>
    TCreature? CloudCaster(TCreature creature) => null;
}

/// <summary>
/// fxengine.pas ConsiderTerrainEffects (CoK 506-547, DKK 515-586): what a creature suffers for standing in a stinking cloud, a
/// cloudkill or an acid pool, over the effect engine (AddEffectWithMessage, the cough and helpless handlers, KillCreature).
/// </summary>
// DECIDED (user, 2026-12-24, MG-1): CoK takes DKK's Cloud Kill (fxengine.pas:550-580, DKK); CoK's source has none.
// DECIDED (user, 2026-12-24, EH-2): a creature that starts to cough loses the spell it was casting (fxengine.pas:543-548, DKK);
// CoK (528-530) leaves it to be cast.
// Unimplemented: what the engine leaves out.
public sealed class TerrainEffects<TCreature>(ITerrainEffectServices<TCreature> services, GoldBoxEffectEngine<TCreature> engine)
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    private const byte StinkingCough = (byte)EffectKind.StinkingCough;
    private const byte Helpless = (byte)EffectKind.Helpless;
    private const byte ImmunePoisonHold = (byte)EffectKind.ImmunePoisonHold;
    private const byte Poisoned = (byte)EffectKind.Poisoned;

    /// <summary>
    /// FxEngine.ConsiderTerrainEffects(creature, terrain): the creature stands where it ended its step. A stinking cloud
    /// (only when <paramref name="terrain"/> is not 0) makes it cough or retch unless undead, helpless or immune; a cloudkill
    /// kills it, or lets a creature of level 5 or 6 save; an acid pool (CoK) burns it for 1d6.
    /// </summary>
    public void Consider(TCreature creature, byte terrain)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (!creature.InPlay)
        {
            return;
        }

        var probe = services.ProbeOwnCells(creature);
        // fxengine.pas:532-533 (DKK): a creature in a cloud outside the view is put in its middle.
        if ((probe.StinkingCloud || probe.Cloudkill) && terrain != 0)
        {
            engine.Messages.Focus(creature.X, creature.Y, 3, 255);
        }

        if (probe.StinkingCloud && terrain != 0 &&
            services.UndeadLevel(creature) == 0 &&
            EffectEngine<TCreature>.Find(creature, Helpless) is null &&
            EffectEngine<TCreature>.Find(creature, ImmunePoisonHold) is null)
        {
            Choke(creature);
        }

        if (probe.Cloudkill && creature.InPlay)
        {
            Cloudkill(creature);
        }

        // fxengine.pas:542-543 (CoK): InflictNonWeaponDamage(cr, 1d6, 0, False).
        // PORT DEFECT: the source words the damage with whatever GDVars.elementMask the last writer left; the port uses mask 0,
        // the value cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 (CoK) leave.
        if (probe.AcidPool && creature.InPlay)
        {
            engine.State.ElementMask = 0;
            engine.InflictNonWeaponDamage(creature, engine.RollDamageDice(1, 6), 0, false);
        }
    }

    private void Choke(TCreature creature)
    {
        var saved = services.RollSavingThrow(creature, 0);
        var previous = engine.State.CurrentCreature;
        if (services.CloudCaster(creature) is { } caster)
        {
            engine.State.CurrentCreature = caster;
        }

        var effect = saved ? StinkingCough : Helpless;
        engine.AddEffectWithMessage(creature, effect, (ushort)(engine.Roll(1, 4) + 1), 255, false, false, saved,
            saved ? "starts to cough" : "chokes and gags from nausea");
        if (EffectEngine<TCreature>.Find(creature, effect) is { } node)
        {
            engine.CallHandler(effect, creature, node, false);
            if (saved && creature.SpellCast > 0)
            {
                engine.Messages.SpellLost(creature, engine.Texts.LostSpell);
                services.RemoveSpell(creature, creature.SpellCast);
                CombatAi<TCreature>.EndActions(creature);
            }
        }

        engine.State.CurrentCreature = previous;
    }

    private void Cloudkill(TCreature creature)
    {
        var dies = creature.HighestLevel switch
        {
            <= 4 => true,
            5 => !services.RollSavingThrow(creature, 252),
            6 => !services.RollSavingThrow(creature, 0),
            _ => false,
        };
        if (dies)
        {
            // fxengine.pas:556-558, 564-566, 572-574 (DKK).
            engine.Messages.CreatureMessage(creature, "is poisoned", false);
            engine.Messages.Pause();
            EffectEngine<TCreature>.AddEffect(creature, Poisoned, 0, 255, false);
            engine.KillCreature(creature, CreatureStatus.Dead);
        }
    }
}
