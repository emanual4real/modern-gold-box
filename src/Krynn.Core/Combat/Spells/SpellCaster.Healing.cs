using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Spells;

// magic.pas (DKK line numbers): the cures and healing spells.
// The messages ("can see", "is healed", "is unpoisoned", "is raised", "is ressurected", "regains intellect", and the cure spells' heal
// status) are printed through engine.Messages. Unimplemented: the redraw of the party panel.
public abstract partial class SpellCaster<TCreature>
{
    // What the healing spells ask of the game's character.

    /// <summary>The caster's deity adds a die to its cures.</summary>
    protected abstract bool HealsBonus(TCreature caster);

    protected abstract int BaseConstitution(TCreature target);

    /// <summary>Resurrection: back in play at full hit points.</summary>
    protected abstract void BringBackAtFullHitPoints(TCreature target);

    /// <summary>Raise Dead: okay and in play with 1 hit point, a point of base Constitution lost.</summary>
    protected abstract void RaiseWithOneHitPoint(TCreature target);

    protected abstract void GiveAHitPointIfNone(TCreature target);

    protected abstract void PutBackInPlay(TCreature target);

    protected const byte Blind = 33;
    protected const byte Poisoned = 55;
    protected const byte SlowPoisonHit = 15;
    protected const byte SlowPoisonEnd = 22;
    protected const byte Feebleminded = 61;
    protected const int Intelligence = 1;
    protected const int Wisdom = 2;
    protected const int Constitution = 4;

    /// <summary>The spell ids magic.pas:InitSpellFns gives each healing handler.</summary>
    protected void RegisterHealing()
    {
        Register(3, SpellCureLightWounds);
        // magic.pas:2875, 2936 and the gift spell: Remove Curse (cleric, 43), the mage's (89) and the gift's (104, C_Spell.REMOVE_CURSE_GIFT) are SpellRemoveCurse.
        Register(43, () => SpellRemoveCurse());
        Register(89, () => SpellRemoveCurse());
        Register(104, () => SpellRemoveCurse());
        Register(7, SpellResurrection);
        Register(17, SpellRestoration);
        Register(37, SpellCureBlindness);
        Register(39, SpellCureDisease);
        Register(53, SpellHeal);
        Register(58, SpellCureSeriousWounds);
        Register(62, SpellPotionOfHealing);
        Register(67, SpellNeutralizePoison);
        Register(71, SpellCureCriticalWounds);
        Register(75, SpellRaiseDead);
        Register(99, SpellHealSelf);
    }

    // SOURCE DEFECT (C# requirement): these handlers read GDVars.spellTargetState.targets[1] without checking that it is set (the source
    // dereferences nil when a spell is cast on no one, or when the first target was dropped); with no first target they do nothing here.
    protected TCreature? First => State.SpellTargets.Count > 0 ? State.SpellTargets[0] : null;

    private bool PriestOfTheHealingGod => HealsBonus(Caster);

    protected bool Restore(TCreature target, int hitPoints) =>
        engine.RestoreHitPoints(target, unchecked((byte)hitPoints), false);

    // The three cure spells announce how well the target is healed (magic.pas:1321, 2105, 2235).
    protected void RestoreAndAnnounce(TCreature target, int hitPoints)
    {
        if (Restore(target, hitPoints))
        {
            var character = target.Character;
            engine.Messages.CreatureMessage(
                target,
                character.CurrentHitPoints == character.MaximumHitPoints ? SpellTexts.FullyHealed : SpellTexts.PartiallyHealed,
                true);
        }
    }

    /// <summary>magic.pas:SpellCureLightWounds (1313-): the first target heals 1d8, and 1d8 more for deity 4.</summary>
    public void SpellCureLightWounds()
    {
        if (State.SpellTargets.Count == 0)
        {
            return;
        }

        var bonus = PriestOfTheHealingGod ? engine.Roll(1, 8) : 0;
        if (First is { } target)
        {
            RestoreAndAnnounce(target, bonus + engine.Roll(1, 8));
        }
    }

    /// <summary>magic.pas:SpellCureSeriousWounds (2096-): 2d8 + 1, and 1d8 more for deity 4.</summary>
    public void SpellCureSeriousWounds()
    {
        if (State.SpellTargets.Count == 0)
        {
            return;
        }

        var bonus = PriestOfTheHealingGod ? engine.Roll(1, 8) : 0;
        if (First is { } target)
        {
            RestoreAndAnnounce(target, bonus + (engine.Roll(2, 8) + 1));
        }
    }

    /// <summary>magic.pas:SpellCureCriticalWounds (2227-): 3d8 + 3, and 1d8 more for deity 4; the bonus is rolled before the targets are looked at.</summary>
    public void SpellCureCriticalWounds()
    {
        var bonus = PriestOfTheHealingGod ? engine.Roll(1, 8) + 3 : 3;
        if (State.SpellTargets.Count == 0)
        {
            return;
        }

        if (First is { } target)
        {
            RestoreAndAnnounce(target, bonus + engine.Roll(3, 8));
        }
    }

    /// <summary>magic.pas:SpellHeal (2032-): cures blindness and feeblemindedness, then heals all but 1d4 of the lost hit points.</summary>
    // SOURCE DEFECT: magic.pas:2043-2051 heal all but d4 of the lost hit points, so a target within 1d4 of full is not healed at all; the
    // Pascal sum is in integers, so none of it wraps.
    public void SpellHeal()
    {
        if (First is not { } target)
        {
            return;
        }

        if (engine.RemoveEffectWithMessage(target, Blind))
        {
            engine.Messages.CreatureMessage(target, SpellTexts.CanSee, false);
        }
        if (engine.RemoveEffectWithMessage(target, Feebleminded))
        {
            engine.Messages.CreatureMessage(target, SpellTexts.RegainsIntellect, false);
            engine.RecalcAbility(target, Intelligence);
            engine.RecalcAbility(target, Wisdom);
        }

        var value = (int)engine.Roll(1, 4);
        var current = target.Character.CurrentHitPoints;
        var maximum = target.Character.MaximumHitPoints;
        value = current + value > maximum ? 0 : maximum - current - value;
        if (Restore(target, value))
        {
            engine.Messages.CreatureMessage(target, SpellTexts.Healed, false);
        }
    }

    /// <summary>magic.pas:SpellPotionOfHealing (2138-): 2d4 + 2.</summary>
    public void SpellPotionOfHealing()
    {
        if (First is { } target)
        {
            if (Restore(target, engine.Roll(2, 4) + 2))
            {
                engine.Messages.NameAnimation(target, true, SpellTexts.Healed);
            }
        }
    }

    /// <summary>magic.pas:SpellHealSelf (2539-): 2d4 + 2.</summary>
    public void SpellHealSelf() => SpellPotionOfHealing();

    /// <summary>magic.pas:SpellCureBlindness (1725-): ends the first target's blindness.</summary>
    public void SpellCureBlindness()
    {
        if (First is { } target && engine.RemoveEffectWithMessage(target, Blind))
        {
            engine.Messages.NameAnimation(target, true, SpellTexts.CanSee);
        }
    }

    /// <summary>magic.pas:CuredDisease (1738-): no disease exists in the game.</summary>
    public static byte CuredDisease() => 0;

    /// <summary>magic.pas:SpellCureDisease (1743-): does nothing, there being no disease to cure.</summary>
    public static void SpellCureDisease() => _ = CuredDisease();

    /// <summary>
    /// magic.pas:SpellResurrection (1355-): a dead target that is not a Silvanesti or Qualinesti elf and has Constitution left comes back
    /// at full hit points, cured of poison.
    /// </summary>
    public void SpellResurrection()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Status == CreatureStatus.Dead && BaseConstitution(target) > 0 && target.Race > Race.QualinestiElf)
        {
            engine.RemoveEffect(target, Poisoned);
            target.Character.Status = CreatureStatus.Okay;
            BringBackAtFullHitPoints(target);
            engine.Messages.CreatureMessage(target, SpellTexts.Resurrected, true);
        }
    }

    /// <summary>
    /// magic.pas:SpellRaiseDead (2265-): a dead or animated target that is not an elf and has Constitution left comes back at 1 hit point,
    /// cured of poison, and loses a point of base Constitution.
    /// </summary>
    public void SpellRaiseDead()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Status is CreatureStatus.Dead or CreatureStatus.Animated
            && BaseConstitution(target) > 0
            && target.Race is not (Race.SilvanestiElf or Race.QualinestiElf))
        {
            State.EffectLock = 1;
            engine.RemoveEffect(target, Poisoned);
            State.EffectLock = 0;
            RaiseWithOneHitPoint(target);
            engine.Messages.CreatureMessage(target, SpellTexts.Raised, true);
        }
    }

    /// <summary>
    /// magic.pas:SpellNeutralizePoison (2180-): an animated target is dropped from the spell; a poisoned one loses the poison and its slow
    /// versions (with the effect lock set, so none comes back), has at least 1 hit point and is okay and in play.
    /// </summary>
    public void SpellNeutralizePoison()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Character.Status == CreatureStatus.Animated)
        {
            State.SpellTargets[0] = null;
        }
        else if (EffectEngine<TCreature>.Find(target, Poisoned) is not null)
        {
            GiveAHitPointIfNone(target);

            State.EffectLock = 1;
            engine.RemoveEffect(target, Poisoned);
            engine.RemoveEffect(target, SlowPoisonEnd);
            engine.RemoveEffect(target, SlowPoisonHit);
            State.EffectLock = 0;
            engine.Messages.CreatureMessage(target, SpellTexts.Unpoisoned, true);
            PutBackInPlay(target);
            target.Character.Status = CreatureStatus.Okay;
        }
        else
        {
            engine.Messages.CreatureMessage(target, SpellTexts.Unaffected, true);
        }
    }

    /// <summary>magic.pas:SpellRestoration: gives back a lost level. A game with no level drain does nothing (decision MG-13).</summary>
    public virtual void SpellRestoration()
    {
    }
}
