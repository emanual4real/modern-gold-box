using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// cbtacts.pas (DKK): how the computer judges a spell: RateSpellTarget (1921), RateSpell (2024) and SelectSpellTarget's nested
/// PickSpellTarget (1005).
/// </summary>
/// <param name="finder">Finds the creatures in range (pathing.pas:BuildTargetList, charhlp.pas:CountTargets, cbtacts.pas:AcquireTarget).</param>
/// <param name="spellRange">magic.pas:CalcSpellRange for the creature that is casting (GDVars.currentCharacter).</param>
/// <param name="current">GDVars.currentCharacter.</param>
public sealed class SpellRating(TargetFinder finder, Func<byte, byte> spellRange, Func<RoundCreature?> current)
{
    internal const byte CureLight = 3;
    private const byte BlessCleric = 1, BlessGift = 105, Prayer = 42, CureSerious = 58, CureCritical = 71, Heal = 53;
    private const byte CharmMammal = 4, CharmMage = 10, CharmGift = 106, MagicMissile = 15, WandMissiles = 65, Sleep = 21;
    private const byte HoldCleric = 23, HoldMage = 49, WandParalyzation = 61, CureBlindness = 37, RemoveCurseCleric = 43, RemoveCurseGift = 104;
    private const byte Fireball = 47, DelayedFireball = 64, FlameStrike = 74, DelayBlast = 108, LightningBolt = 51;
    private const byte SlayLiving = 76, DeathSpell = 56, Poison = 68, MassCharm = 111, CharmMonsters = 81, Confusion = 82, Fear = 84;
    private const byte Cloudkill = 91, HoldMonsters = 94;

    private const byte BlessEffect = 1, ShieldEffect = 17, BlindEffect = 33, CursedEffect = 36, PrayerEffect = 49, HeldEffect = 52;
    private const byte SleepEffect = 53, MajorGlobe = 59, MinorGlobe = 63, ImmuneElectricity = 65, HealedByFire = 76, ImmuneConfusion = 80;
    private const byte ImmuneFear = 92, ImmuneCharmSleep = 96, ImmuneHold = 97, ImmunePoisonHold = 99;

    private static bool Has(RoundCreature creature, byte effect) => CharacterRules.HasEffect(creature.Character, effect) is not null;

    /// <summary>
    /// cbtacts.pas:RateSpellTarget: -10 on the wrong team (or a fire spell on a creature healed by fire), 1 when the spell would affect
    /// the creature (by the spell's own test, or for the rest when it lacks the spell's effect), otherwise 0. A minor globe stops spells
    /// below level 4, a major globe below level 5, and spell resistance above 50 every spell.
    /// </summary>
    // Unimplemented: effect 91 (the yell target) that CountTargets lets swap a target to the front (see TargetFinder).
    public sbyte RateSpellTarget(RoundCreature candidate, byte spellId, byte team)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if ((byte)candidate.Character.Combat.Side != team)
        {
            return -10;
        }

        var character = candidate.Character;
        var row = SpellTable.Get(spellId) ?? default;
        sbyte result = 0;
        switch (spellId)
        {
            case BlessGift or BlessCleric:
                if (!Has(candidate, BlessEffect) && finder.CountTargets(candidate, 1, false) == 0)
                {
                    result = 1;
                }

                break;
            case Prayer:
                if (current() is { } caster && !Has(caster, PrayerEffect))
                {
                    result = 1;
                }

                break;
            case CureLight or CureSerious or CureCritical or Heal:
                if (character.HitPoints.Maximum > character.HitPoints.Current)
                {
                    result = 1;
                }

                break;
            case CharmMammal:
                if (character.Identity.Race < Race.Monster || (character.Identity.TypeFlags & 0x10) != 0)
                {
                    result = 1;
                }

                break;
            case CharmGift or CharmMage:
                if ((character.Identity.TypeFlags & 0x02) != 0 || candidate.IconSize == 1)
                {
                    result = 1;
                }

                break;
            case WandMissiles or MagicMissile:
                result = Has(candidate, ShieldEffect) ? (sbyte)0 : (sbyte)1;
                break;
            case Sleep:
                if (character.Progression.HighestLevel < 5 && !Has(candidate, ImmuneCharmSleep) && !Has(candidate, SleepEffect))
                {
                    result = 1;
                }

                break;
            case HoldCleric or HoldMage:
                if (character.Identity.Race < Race.Monster && !Has(candidate, ImmuneHold) && !Has(candidate, HeldEffect))
                {
                    result = 1;
                }

                break;
            case CureBlindness:
                result = Has(candidate, BlindEffect) ? (sbyte)1 : (sbyte)0;
                break;
            case RemoveCurseGift or RemoveCurseCleric:
                result = Has(candidate, CursedEffect) ? (sbyte)1 : (sbyte)0;
                break;
            case Fireball or DelayedFireball or FlameStrike or DelayBlast:
                result = Has(candidate, HealedByFire) ? (sbyte)-10 : (sbyte)1;
                break;
            case LightningBolt:
                result = Has(candidate, ImmuneElectricity) ? (sbyte)0 : (sbyte)1;
                break;
            case SlayLiving or DeathSpell:
                result = (character.Identity.ImmunityFlags & 0x08) == 0 ? (sbyte)1 : (sbyte)0;
                break;
            case WandParalyzation or HoldMonsters:
                result = Has(candidate, ImmuneHold) ? (sbyte)0 : (sbyte)1;
                break;
            case Poison:
                result = Has(candidate, ImmunePoisonHold) ? (sbyte)0 : (sbyte)1;
                break;
            case MassCharm or CharmMonsters:
                result = (character.Identity.TypeFlags & 0x02) != 0 ? (sbyte)1 : (sbyte)0;
                break;
            case Confusion:
                result = Has(candidate, ImmuneConfusion) ? (sbyte)0 : (sbyte)1;
                break;
            case Fear:
                result = Has(candidate, ImmuneFear) ? (sbyte)0 : (sbyte)1;
                break;
            case Cloudkill:
                result = character.Progression.HighestLevel < 6 ? (sbyte)1 : (sbyte)0;
                break;
            default:
                result = row.EffectId == 0 || !Has(candidate, row.EffectId) ? (sbyte)1 : (sbyte)0;
                break;
        }

        if (result > 0)
        {
            if (row.Level < 5 && Has(candidate, MajorGlobe))
            {
                result = 0;
            }

            if (row.Level < 4 && Has(candidate, MinorGlobe))
            {
                result = 0;
            }

            if (character.Combat.SpellResistance > 50)
            {
                result = 0;
            }
        }

        return result;
    }

    /// <summary>
    /// cbtacts.pas:RateSpell: the score of a spell for the computer: the caster itself for a single-target spell, otherwise the creatures
    /// within the spell's range, nearest first, until one rates above 0. Each is judged against the caster's own side for a
    /// non-offensive spell and against its enemies otherwise. Above 0 when there is a worthwhile target.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:2054 returns a Byte from a ShortInt score, so a creature of the wrong team (-10) comes back as 246;
    // callers test for above 0. The score is returned as a Byte as in the source.
    public byte RateSpell(RoundCreature character, byte spellId)
    {
        ArgumentNullException.ThrowIfNull(character);
        var row = SpellTable.Get(spellId) ?? default;
        var team = row.Hostile == 0 ? (byte)character.Character.Combat.Side : (byte)CharacterRules.EnemyTeam(character.Character);
        sbyte result;
        if (row.Targeting == 0)
        {
            result = RateSpellTarget(character, spellId, team);
        }
        else
        {
            var list = finder.BuildTargetList(character, spellRange(spellId));
            result = 0;
            for (var index = 0; index < list.Count && result <= 0; index++)
            {
                result = RateSpellTarget(list[index].Target, spellId, team);
            }
        }

        return unchecked((byte)result);
    }

    /// <summary>
    /// cbtacts.pas:SelectSpellTarget's PickSpellTarget (1005): the nearest suitable creature within the spell's range, taken when
    /// RateSpellTarget rates it above 0; the caster's target becomes it. Null when there is none.
    /// </summary>
    public RoundCreature? PickSpellTarget(RoundCreature caster, byte spellId)
    {
        ArgumentNullException.ThrowIfNull(caster);
        var row = SpellTable.Get(spellId) ?? default;
        var allies = row.Hostile == 0;
        if (!finder.AcquireTarget(caster, spellRange(spellId), false, true, allies) || caster.Target is not { } candidate)
        {
            return null;
        }

        var team = allies ? (byte)caster.Character.Combat.Side : (byte)CharacterRules.EnemyTeam(caster.Character);
        return RateSpellTarget(candidate, spellId, team) > 0 ? candidate : null;
    }
}
