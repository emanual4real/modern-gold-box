using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>What the computer's judgement of a spell reads of the game's spell table.</summary>
/// <param name="Targeting">CoK <c>area</c>, DKK <c>targeting</c>: the same codes; 0 is the caster, 8 and up an area.</param>
/// <param name="EffectId">The effect the spell installs, as the shared effect number; 0 for none.</param>
/// <param name="Hostile">CoK <c>offensive</c>, DKK <c>hostile</c>: it is aimed at the other side.</param>
public readonly record struct ComputerSpell(int Level, byte Targeting, byte EffectId, bool Hostile, byte AiPriority, bool CombatOk);

/// <summary>What the rating asks of a game's fight. Ranges and lists are those of the creature that is casting.</summary>
public interface IComputerSpellHost<TCreature>
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    ComputerSpell Spell(byte spell);

    /// <summary>magic.pas:CalcSpellRange for the caster.</summary>
    byte SpellRange(TCreature caster, byte spell);

    /// <summary>charhlp.pas:CountTargets: the creatures of the other side within range.</summary>
    int CountEnemies(TCreature creature, int range);

    /// <summary>pathing.pas:BuildTargetList: the creatures within range, nearest first, the seeker included.</summary>
    IReadOnlyList<TCreature> TargetList(TCreature seeker, int range);

    /// <summary>
    /// cbtacts.pas:AcquireTarget, dropping the current target: a creature of the other side, or with <paramref name="allies"/> of the
    /// caster's own (decision CH-12). Sets the caster's target.
    /// </summary>
    bool AcquireTarget(TCreature caster, byte range, bool allies);

    /// <summary>cbtacts.pas:FindCureTarget: who Cure Light Wounds goes to; null for no one.</summary>
    TCreature? CureTarget(TCreature caster);
}

/// <summary>
/// How the computer chooses and aims a spell, DKK's rules for both games: cbtacts.pas:RateSpellTarget (1921), RateSpell (2024) and
/// PickSpellTarget (1005), combatai.pas:PickCastableSpell (148-217) and SelectSpellToCast (224-249), all DKK.
/// </summary>
// DECIDED (user, 2026-12-24, CB-8b to CB-8d): CoK takes these in place of its SelectSpellToCast (combatai.pas:251-298) and
// DecideCastSpell (combatai.pas:143-191). Spell and effect numbers here are the shared ones.
public static class ComputerSpells
{
    public const byte CureLight = 3;
    private const byte BlessCleric = 1, BlessGift = 105, Prayer = 42, CureSerious = 58, CureCritical = 71, Heal = 53;
    private const byte CharmMammal = 4, CharmMage = 10, CharmGift = 106, MagicMissile = 15, WandMissiles = 65, Sleep = 21;
    private const byte HoldCleric = 23, HoldMage = 49, WandParalyzation = 61, CureBlindness = 37, RemoveCurseCleric = 43, RemoveCurseGift = 104;
    private const byte Fireball = 47, DelayedFireball = 64, FlameStrike = 74, DelayBlast = 108, LightningBolt = 51;
    private const byte SlayLiving = 76, DeathSpell = 56, Poison = 68, MassCharm = 111, CharmMonsters = 81, Confusion = 82, Fear = 84;
    private const byte Cloudkill = 91, HoldMonsters = 94;

    private const byte BlessEffect = 1, ShieldEffect = 17, BlindEffect = 33, CursedEffect = 36, PrayerEffect = 49, HeldEffect = 52;
    private const byte SleepEffect = 53, MajorGlobe = 59, MinorGlobe = 63, ImmuneElectricity = 65, HealedByFire = 76, ImmuneConfusion = 80;
    private const byte ImmuneFear = 92, ImmuneCharmSleep = 96, ImmuneHold = 97, ImmunePoisonHold = 99;

    private static bool Has<T>(T creature, byte effect)
        where T : CombatCreature, IKrynnEffectSubject => EffectEngine<T>.Find(creature, effect) is not null;

    private static CombatSide EnemyOf(CombatSide side) => side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player;

    /// <summary>
    /// cbtacts.pas:RateSpellTarget: -10 on the wrong team (or a fire spell on a creature healed by fire), 1 when the spell would affect
    /// the creature (by the spell's own test, or for the rest when it lacks the spell's effect), otherwise 0. A minor globe stops spells
    /// below level 4, a major globe below level 5, and spell resistance above 50 every spell.
    /// </summary>
    public static sbyte RateTarget<T>(IComputerSpellHost<T> host, T? caster, T candidate, byte spellId, CombatSide team)
        where T : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.Side != team)
        {
            return -10;
        }

        var row = host.Spell(spellId);
        sbyte result = 0;
        switch (spellId)
        {
            case BlessGift or BlessCleric:
                if (!Has(candidate, BlessEffect) && host.CountEnemies(candidate, 1) == 0)
                {
                    result = 1;
                }

                break;
            case Prayer:
                if (caster is not null && !Has(caster, PrayerEffect))
                {
                    result = 1;
                }

                break;
            case CureLight or CureSerious or CureCritical or Heal:
                if (candidate.MaximumHitPoints > candidate.HitPoints)
                {
                    result = 1;
                }

                break;
            case CharmMammal:
                if (candidate.Race < Race.Monster || (candidate.TypeFlags & 0x10) != 0)
                {
                    result = 1;
                }

                break;
            case CharmGift or CharmMage:
                if ((candidate.TypeFlags & 0x02) != 0 || candidate.IconSize == 1)
                {
                    result = 1;
                }

                break;
            case WandMissiles or MagicMissile:
                result = Has(candidate, ShieldEffect) ? (sbyte)0 : (sbyte)1;
                break;
            case Sleep:
                if (candidate.HighestLevel < 5 && !Has(candidate, ImmuneCharmSleep) && !Has(candidate, SleepEffect))
                {
                    result = 1;
                }

                break;
            case HoldCleric or HoldMage:
                if (candidate.Race < Race.Monster && !Has(candidate, ImmuneHold) && !Has(candidate, HeldEffect))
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
                result = (candidate.ImmunityFlags & 0x08) == 0 ? (sbyte)1 : (sbyte)0;
                break;
            case WandParalyzation or HoldMonsters:
                result = Has(candidate, ImmuneHold) ? (sbyte)0 : (sbyte)1;
                break;
            case Poison:
                result = Has(candidate, ImmunePoisonHold) ? (sbyte)0 : (sbyte)1;
                break;
            case MassCharm or CharmMonsters:
                result = (candidate.TypeFlags & 0x02) != 0 ? (sbyte)1 : (sbyte)0;
                break;
            case Confusion:
                result = Has(candidate, ImmuneConfusion) ? (sbyte)0 : (sbyte)1;
                break;
            case Fear:
                result = Has(candidate, ImmuneFear) ? (sbyte)0 : (sbyte)1;
                break;
            case Cloudkill:
                result = candidate.HighestLevel < 6 ? (sbyte)1 : (sbyte)0;
                break;
            default:
                result = row.EffectId == 0 || !Has(candidate, row.EffectId) ? (sbyte)1 : (sbyte)0;
                break;
        }

        if (result > 0
            && ((row.Level < 5 && Has(candidate, MajorGlobe)) || (row.Level < 4 && Has(candidate, MinorGlobe))
                || candidate.SpellResistance > 50))
        {
            result = 0;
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
    public static byte Rate<T>(IComputerSpellHost<T> host, T caster, byte spellId)
        where T : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(caster);
        var row = host.Spell(spellId);
        var team = row.Hostile ? EnemyOf(caster.Side) : caster.Side;
        sbyte result = 0;
        if (row.Targeting == 0)
        {
            result = RateTarget(host, caster, caster, spellId, team);
        }
        else
        {
            var list = host.TargetList(caster, host.SpellRange(caster, spellId));
            for (var index = 0; index < list.Count && result <= 0; index++)
            {
                result = RateTarget(host, caster, list[index], spellId, team);
            }
        }

        return unchecked((byte)result);
    }

    /// <summary>
    /// cbtacts.pas:SelectSpellTarget's PickSpellTarget (1005): the suitable creature AcquireTarget picks within the spell's range, taken
    /// when it rates above 0; the caster's target becomes it. Null when there is none.
    /// </summary>
    public static T? PickTarget<T>(IComputerSpellHost<T> host, T caster, byte spellId)
        where T : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(caster);
        var allies = !host.Spell(spellId).Hostile;
        if (!host.AcquireTarget(caster, host.SpellRange(caster, spellId), allies) || caster.Target is not T candidate)
        {
            return null;
        }

        return RateTarget(host, caster, candidate, spellId, allies ? caster.Side : EnemyOf(caster.Side)) > 0 ? candidate : null;
    }

    /// <summary>
    /// Whether a spell is worth casting now: Cure Light Wounds when FindCureTarget finds someone (decision CB-8f), any other when it
    /// rates above 0 as a ShortInt.
    /// </summary>
    public static bool WorthCasting<T>(IComputerSpellHost<T> host, T caster, byte spellId)
        where T : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(host);
        return spellId == CureLight
            ? host.CureTarget(caster) is not null
            : unchecked((sbyte)Rate(host, caster, spellId)) > 0;
    }

    /// <summary>
    /// combatai.pas:PickCastableSpell: sorts the memorized combat spells by AI priority, highest first, and returns the first one, repeats
    /// skipped, that <paramref name="worthCasting"/> accepts; 0 when none is. <paramref name="slots"/> holds each memorized slot's spell,
    /// with bit 7 set for one still waiting for rest, and 0 for an empty slot.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:166 starts the sort at memorized slot 1, so the spell in slot 0 is never picked.
    // A spell of equal priority goes ahead of those already sorted (combatai.pas:174-186), so among equals the later slot comes first.
    public static byte Pick(IReadOnlyList<byte> slots, Func<byte, ComputerSpell> row, Func<byte, bool> worthCasting)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(worthCasting);
        var sorted = new List<byte>();
        for (var slot = 1; slot < slots.Count; slot++)
        {
            var value = slots[slot];
            if (value is > 0 and < 0x80 && row(value).CombatOk)
            {
                var at = 0;
                while (at < sorted.Count && row(sorted[at]).AiPriority > row(value).AiPriority)
                {
                    at++;
                }

                sorted.Insert(at, value);
            }
        }

        byte last = 0;
        foreach (var spell in sorted)
        {
            if (spell == last)
            {
                continue;
            }

            last = spell;
            if (worthCasting(spell))
            {
                return spell;
            }
        }

        return 0;
    }

    /// <summary>
    /// combatai.pas:SelectSpellToCast: the picked spell is cast only when a d100 beats four times the caster's Fighter, Knight, Paladin
    /// and Ranger levels and the spell's AI priority is at least a d5. No die is rolled without a spell.
    /// </summary>
    public static bool Casts<T>(T caster, byte spellId, byte aiPriority, IRandom random)
        where T : CombatCreature, IKrynnEffectSubject
    {
        ArgumentNullException.ThrowIfNull(caster);
        // The sum and the product are Bytes (range checks are off), so they wrap.
        var levels = unchecked((byte)(caster.ClassLevel(CharacterClass.Fighter) + caster.ClassLevel(CharacterClass.Knight) +
            caster.ClassLevel(CharacterClass.Paladin) + caster.ClassLevel(CharacterClass.Ranger)));
        var dice = new DiceRoller(random);
        return spellId != 0 && dice.Roll(1, 100) > unchecked((byte)(levels * 4)) && aiPriority >= dice.Roll(1, 5);
    }
}
