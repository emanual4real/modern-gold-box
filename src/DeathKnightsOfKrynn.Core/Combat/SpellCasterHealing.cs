using Krynn.Core.Characters;
using Krynn.Core.Deities;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the cures and healing spells.
// Unimplemented: the messages they print through PrintNameStringAnim and PrintCreatureMessage ("can see", "is healed", "is un-poisoned",
// "is raised", "is resurrected", "regains intellect") and the redraw of the party panel. AnnounceHealStatus (magic.pas:1321, 2105, 2235)
// is ported in CombatMessageRules; the three cure spells that call it are not yet wired to it.
public sealed partial class SpellCaster
{
    private const byte Blind = 33;
    private const byte Poisoned = 55;
    private const byte SlowPoisonHit = 15;
    private const byte SlowPoisonEnd = 22;
    private const byte Feebleminded = 61;
    private const int Intelligence = 1;
    private const int Wisdom = 2;
    private const int Constitution = 4;

    /// <summary>The spell ids magic.pas:InitSpellFns gives each healing handler.</summary>
    private void RegisterHealing()
    {
        Register(3, SpellCureLightWounds);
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
    private RoundCreature? First => State.SpellTargets.Count > 0 ? State.SpellTargets[0] : null;

    private bool PriestOfTheHealingGod => DeityRules.HealsBonus(Caster.Character.Identity.Deity);

    private void Restore(RoundCreature target, int hitPoints) =>
        engine.RestoreHitPoints(target, unchecked((byte)hitPoints), false);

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
            Restore(target, bonus + engine.Roll(1, 8));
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
            Restore(target, bonus + (engine.Roll(2, 8) + 1));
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
            Restore(target, bonus + engine.Roll(3, 8));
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

        engine.RemoveEffectWithMessage(target, Blind);
        if (engine.RemoveEffectWithMessage(target, Feebleminded))
        {
            engine.RecalcAbility(target, Intelligence);
            engine.RecalcAbility(target, Wisdom);
        }

        var value = (int)engine.Roll(1, 4);
        var hit = target.Character.HitPoints;
        value = hit.Current + value > hit.Maximum ? 0 : hit.Maximum - hit.Current - value;
        Restore(target, value);
    }

    /// <summary>magic.pas:SpellPotionOfHealing (2138-): 2d4 + 2.</summary>
    public void SpellPotionOfHealing()
    {
        if (First is { } target)
        {
            Restore(target, engine.Roll(2, 4) + 2);
        }
    }

    /// <summary>magic.pas:SpellHealSelf (2539-): 2d4 + 2.</summary>
    public void SpellHealSelf() => SpellPotionOfHealing();

    /// <summary>magic.pas:SpellCureBlindness (1725-): ends the first target's blindness.</summary>
    public void SpellCureBlindness()
    {
        if (First is { } target)
        {
            engine.RemoveEffectWithMessage(target, Blind);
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

        var character = target.Character;
        if (character.Status == CreatureStatus.Dead && character.Abilities[Constitution].Base > 0 && character.Identity.Race > Race.QualinestiElf)
        {
            engine.RemoveEffect(target, Poisoned);
            target.Character = target.Character with
            {
                Status = CreatureStatus.Okay,
                Enabled = true,
                HitPoints = target.Character.HitPoints with { Current = target.Character.HitPoints.Maximum },
            };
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

        var character = target.Character;
        if (character.Status is CreatureStatus.Dead or CreatureStatus.Animated
            && character.Abilities[Constitution].Base > 0
            && character.Identity.Race is not (Race.SilvanestiElf or Race.QualinestiElf))
        {
            State.EffectLock = 1;
            engine.RemoveEffect(target, Poisoned);
            State.EffectLock = 0;
            var abilities = target.Character.Abilities.ToArray();
            abilities[Constitution] = abilities[Constitution] with { Base = (byte)(abilities[Constitution].Base - 1) };
            target.Character = target.Character with { Status = CreatureStatus.Okay, Enabled = true, Abilities = abilities };
            engine.RecalcAbility(target, Constitution);
            target.Character = target.Character with { HitPoints = target.Character.HitPoints with { Current = 1 } };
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
        else if (CharacterRules.HasEffect(target.Character, Poisoned) is not null)
        {
            if (target.Character.HitPoints.Current == 0)
            {
                target.Character = target.Character with { HitPoints = target.Character.HitPoints with { Current = 1 } };
            }

            State.EffectLock = 1;
            engine.RemoveEffect(target, Poisoned);
            engine.RemoveEffect(target, SlowPoisonEnd);
            engine.RemoveEffect(target, SlowPoisonHit);
            State.EffectLock = 0;
            target.Character = target.Character with { Enabled = true, Status = CreatureStatus.Okay };
        }
    }

    /// <summary>
    /// magic.pas:SpellRestoration (1459-): gives back one lost level, in the class that needs the least experience for it, with a share
    /// of the lost hit points; experience returns to the old total when that was the only lost level.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas:1478-1481 read the experience table at level + 1 (up to 19) for a class at level 18 or 17,
    // beyond the table's 18 levels; the table's -1 entries are read where it ends, and an index past it is taken as -1.
    public void SpellRestoration()
    {
        if (First is not { } target)
        {
            return;
        }

        var character = target.Character;
        var levels = character.Progression.ClassLevels.ToArray();
        var oldLevels = character.Progression.OldClassLevels;
        var bestIndex = 17;
        long bestValue = ClassTables.ClassProgression[5].Experience[12];
        var active = oldLevels.Take(8).Count(level => level > 0);
        var anyModes = 0;
        for (var index = 0; index < 8; index++)
        {
            if (levels[index] >= oldLevels[index])
            {
                continue;
            }

            anyModes = unchecked((byte)(anyModes + (byte)(oldLevels[index] - levels[index])));
            var row = ClassTables.ClassProgression[ClassCalculator.ClassSuborderIndex(character, (byte)index)];
            var at = levels[index] - 1;
            var needed = at >= 0 && at < row.Experience.Length ? row.Experience[at] : -1;
            if (needed <= bestValue)
            {
                bestValue = needed;
                bestIndex = index;
            }
        }

        if (bestIndex != 17)
        {
            var hit = character.HitPoints;
            if (hit.Maximum < hit.OldMaximum)
            {
                unchecked
                {
                    var share = (byte)((hit.OldMaximum - hit.Maximum) / anyModes);
                    var reduction = (byte)((levels[bestIndex] + 1 < ClassTables.FirstFixedHpLevel[bestIndex]
                        ? ClassCalculator.ClassConAdj(character, (byte)bestIndex) / active
                        : 0));
                    hit = hit with
                    {
                        Current = (byte)(hit.Current + share),
                        BaseMaximum = (byte)(hit.BaseMaximum + (byte)(share - reduction)),
                        Maximum = (byte)(hit.Maximum + share),
                    };
                }
            }

            levels[bestIndex]++;
            character = character with { HitPoints = hit, Progression = character.Progression with { ClassLevels = levels } };
            character = ClassCalculator.RecalcClassStats(character, engine.Services.ItemTable);
            var experience = anyModes == 1 && character.Progression.Experience < character.Progression.OldExperience
                ? character.Progression.OldExperience
                : (int)bestValue;
            character = character with { Progression = character.Progression with { Experience = experience } };
        }

        character = character with
        {
            Progression = character.Progression with { LevelUpReady = CharacterRules.CanLevelUp(character) ? (byte)1 : (byte)0 },
        };
        target.Character = character;
    }
}
