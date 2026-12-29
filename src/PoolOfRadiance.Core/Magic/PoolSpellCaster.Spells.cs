using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Magic;

public sealed partial class PoolSpellCaster
{
    private const byte Charm = 0x0B;
    private const byte Enlarge = 0x0C;
    private const byte SlowPoisonHit = 0x0F;
    private const byte PoisonAid = 0x16;
    private const byte Helpless = 0x1F;
    private const byte Animate = 0x20;
    private const byte Disease = 0x22;
    private const byte BestowedCurse = 0x24;
    private const byte StrengthSpell = 0x26;
    private const byte Slowed = 0x2A;
    private const byte Weakening = 0x2B;
    private const byte Diseased = 0x2C;
    private const byte MummyDisease = 0x32;
    private const byte Poisoned = 0x37;
    private const byte MummyRot = 0x39;
    private const byte Revival = 0x4E;
    private const byte CloudEffect = 0x28;

    // OVL22.PAS, InitSpellHandlers, by Pool of Radiance's numbers.
    protected override void RegisterGameSpells()
    {
        On(1, () => CastOneSide(Caster.Side, effects.InCombat, "is Blessed"));
        On(2, () => CastOneSide(Caster.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player, false, "is Cursed"));
        On(3, () => Heal(effects.Roll(1, 8), ShowHealResult));
        On(4, () => Damage(effects.RollDamageDice(1, 8), 0x08));
        Say("is affected", 5, 11, 18, 22, 29);
        Say("is protected", 6, 7, 16, 17, 52, 53, 54);
        Say("is cold-resistant", 8);
        On(9, SpellBurningHands);
        On(10, CharmPerson);
        On(12, CastEnlarge);
        On(13, CastReduce);
        On(14, CastFriends);
        On(15, CastMagicMissile);
        Say("is shielded", 19);
        On(20, SpellShockingGrasp);
        On(21, SpellSleep);
        On(23, SpellHold);
        On(49, SpellHold);
        Say("is fire resistant", 24);
        Say("is silenced", 25);
        On(26, CastSlowPoison);
        On(27, CastSnakeCharm);
        On(28, SpellSpiritualHammer);
        Say("is invisible", 30, 50, 63);
        Say("Knock-Knock", 31);
        On(32, () => ResolveCurrent(effects.Roll(1, 4), "is duplicated"));
        Say("is weakened", 33);
        On(34, CastStinkingCloud);
        On(35, CastStrength);
        On(36, CastAnimateDead);
        On(37, SpellCureBlindness);
        Say("is blind", 38);
        On(39, () => CureDisease());
        On(40, () => ResolveSpell(State.CurrentSpellIndex, 0, true, 0, 0, "is diseased"));
        On(41, CastDispelMagic);
        On(46, CastDispelMagic);
        On(42, SpellPrayer);
        On(43, CastRemoveCurse);
        Say("has been cursed!", 44);
        Say("is blinking", 45);
        On(47, SpellFireball);
        On(64, SpellFireball);
        On(51, CastLightningBolt);
        On(60, CastMonsterBeam);
        On(48, () => HasteSlowLogic(Effect(Slowed), Caster.Side, "is Hasted"));
        On(55, () => HasteSlowLogic(HastedEffect, Caster.Side == CombatSide.Player ? CombatSide.Enemy : CombatSide.Player, "is Slowed"));
        On(56, CastRestoration);
        On(57, CastMonsterHaste);
        On(58, CastMonsterHeal);
        On(59, () => GiveStrength(21, 0));
        Say("is paralyzed", 61);
        On(62, () => Heal((byte)(effects.Roll(2, 4) + 2), ShowHealed));
        On(65, () => Damage((byte)(effects.RollDamageDice(2, 4) + 2), 0x08));
        On(66, SpellNoEffect);
        On(67, () => ResolveSpell(State.CurrentSpellIndex, 255, true, 0, 0, "is Reading"));
    }

    private void On(byte number, Action handler) => Register(Spell(number), handler);

    // ApplySpellToTargets with a message and nothing of its own.
    private void Say(string message, params byte[] numbers)
    {
        foreach (var number in numbers)
        {
            On(number, () => ResolveCurrent(0, message));
        }
    }

    private void Damage(byte damage, byte element) => ResolveSpell(State.CurrentSpellIndex, 0, false, damage, element);

    private bool Cure(PoolCreature creature, byte number) => effects.RemoveEffectWithMessage(creature, Effect(number));

    private void Drop(PoolCreature creature, byte number) => effects.RemoveEffect(creature, Effect(number));

    // OVL24.PAS:739-760, HealCharacter with flag 0: mummy rot stops it.
    private void Heal(int hitPoints, Action<PoolCreature> healed)
    {
        if (First is { } target && PoolEffectEngine.Affect(target, MummyDisease) is null &&
            Restore(target, hitPoints))
        {
            healed(target);
        }
    }

    // RES12.PAS, ShowHealResult.
    private void ShowHealResult(PoolCreature target) =>
        effects.Messages.CreatureMessage(
            target,
            target.Member.CurrentHitPoints == target.Member.MaximumHitPoints ? "is fully healed" : "is partially healed",
            true);

    private void ShowHealed(PoolCreature target) => effects.Messages.CreatureMessage(target, "is Healed", true);

    private void CharmPerson()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Member.CreatureType > Person || target.Member.CombatSize > 1)
        {
            effects.Messages.CreatureMessage(target, "is unaffected", true);
            return;
        }

        ResolveSpell(State.CurrentSpellIndex, CasterSideStrength(128), true, 0, 0, "is charmed");
        RunHandlerIfAffected(target, Effect(Charm));
    }

    // OVL22.PAS, CastEnlarge: 18 and a percentile by the caster's level.
    // SOURCE DEFECT (C# requirement): a level above 6 leaves the percentile unset; it takes the highest.
    private void CastEnlarge()
    {
        ReadOnlySpan<byte> percentiles = [0, 1, 51, 76, 91, 100];
        GiveStrength(18, percentiles[Math.Clamp((int)Level, 1, percentiles.Length) - 1]);
    }

    private void GiveStrength(byte strength, byte percent)
    {
        if (First is not { } target)
        {
            return;
        }

        var (raised, data) = PoolStrength.Raise(target.Member, strength, percent);
        if (raised)
        {
            effects.Host.RecalcStats(target);
            effects.Messages.CreatureMessage(target, "is stronger", true);
        }

        var number = Number(State.CurrentSpellIndex) == 12 ? Enlarge : StrengthSpell;
        PoolEffectEngine.AddEffect(target, Effect(number), Duration(State.CurrentSpellIndex, Level), data, true);
    }

    private void CastReduce()
    {
        if (First is { } target && !effects.Host.RollSavingThrow(target, 4, 0) && Cure(target, Enlarge))
        {
            effects.Messages.CreatureMessage(target, "has been reduced", true);
        }
    }

    // The effect keeps the charisma before the roll.
    private void CastFriends()
    {
        if (First is not { } target)
        {
            return;
        }

        var charisma = target.Member.Abilities[(int)Ability.Charisma];
        target.Member.Abilities[(int)Ability.Charisma] = (byte)Math.Min(charisma + effects.Roll(2, 4), 25);
        ResolveSpell(State.CurrentSpellIndex, charisma, true, 0, 0, "is friendly");
    }

    // One missile for each two levels or part of two, of 1d4 + 1.
    // DECIDED (user, 2026-12-29): OVL22.PAS, CastMagicMissile: level div 2 gives a level 1 magic-user no missile; (level + 1)
    // div 2, as in the Krynn games (DKK magic.pas:1452-1457).
    private void CastMagicMissile()
    {
        var missiles = (byte)((Level + 1) / 2);
        Damage((byte)(effects.RollDamageDice(missiles, 4) + missiles), 0x08);
    }

    private void CastSlowPoison()
    {
        if (First is not { } target)
        {
            return;
        }

        if (target.Member.Status == CreatureStatus.Animated)
        {
            State.SpellTargets[0] = null;
            return;
        }

        if (PoolEffectEngine.Affect(target, Poisoned) is null)
        {
            return;
        }

        if (target.Member.CurrentHitPoints == 0)
        {
            target.Member.CurrentHitPoints = 1;
        }

        ResolveSpell(State.CurrentSpellIndex, 255, true, 0, 0, "is affected");
        effects.CallHandler(Effect(Revival), target, null, true);
        PoolEffectEngine.AddEffect(target, Effect(SlowPoisonHit), 10, 255, true);
    }

    // Snakes and scorpions, while their hit points stay within the caster's.
    private void CastSnakeCharm()
    {
        int budget = Caster.Member.CurrentHitPoints;
        State.SpellTargets.Clear();
        foreach (var creature in host.Creatures)
        {
            if (creature.Member.CreatureType == Snake && budget >= creature.Member.CurrentHitPoints)
            {
                budget -= creature.Member.CurrentHitPoints;
                State.SpellTargets.Add(creature);
            }
        }

        ResolveCurrent(0, "is charmed");
    }

    // OVL22.PAS, CastStrength: a die by class; above 18 a fighter takes a percentile.
    // SOURCE DEFECT (C# requirement): a target with no class leaves the die unset (ovl22:1F47); it adds nothing.
    private void CastStrength()
    {
        if (First is not { } target)
        {
            return;
        }

        var member = target.Member;
        var fighter = member.Level(CharacterClass.Fighter) > 0;
        var bonus = 0;
        if (member.Level(CharacterClass.MagicUser) > 0)
        {
            bonus = effects.Roll(1, 4);
        }

        if (member.Level(CharacterClass.Cleric) > 0 || member.Level(CharacterClass.Thief) > 0)
        {
            bonus = effects.Roll(1, 6);
        }

        if (fighter)
        {
            bonus = effects.Roll(1, 8);
        }

        var strength = member.Score(Ability.Strength) + bonus;
        var percent = 0;
        if (strength > 18)
        {
            percent = fighter ? Math.Min(member.ExceptionalStrength + (strength - 18) * 10, 100) : 0;
            strength = 18;
        }

        GiveStrength((byte)strength, (byte)percent);
    }

    // The dead of the party's own kind rise on the caster's side, one for each caster level.
    private void CastAnimateDead()
    {
        State.AreaSpellActive = 1;
        var level = Level;
        var left = (int)level;
        State.SpellTargets.Clear();
        foreach (var creature in host.Creatures)
        {
            var member = creature.Member;
            if (left <= 0 || member.Status != CreatureStatus.Dead || member.CreatureType != 0 || !host.Place(creature))
            {
                continue;
            }

            var data = unchecked((byte)((int)creature.Side * 16 + level));
            creature.Side = Caster.Side;
            member.Side = Caster.Member.Side;
            member.QuickFight = true;
            member.Movement = 6;
            Array.Clear(member.MemorizedSpells);
            member.Npc = (byte)(member.Npc > 0x7F ? 0xB2 : 0xB3);
            member.CreatureType = Undead;
            creature.Target = null;
            left--;
            member.Status = CreatureStatus.Okay;
            member.CurrentHitPoints = member.MaximumHitPoints;
            effects.ApplyAffect(creature, Animate, 0, data, true, false, false, "is animated");
            member.Status = CreatureStatus.Animated;
        }
    }

    // OVL22.PAS, CastStinkingCloud, on the shared four-square cloud; the caster's effect ends it.
    private void CastStinkingCloud()
    {
        var level = Level;
        SpellStinkingCloud();
        var data = host.TrackCloud(Caster, host.Field.Clouds[0], level);
        PoolEffectEngine.AddEffect(Caster, Effect(CloudEffect), level, data, true);
    }

    // OVL22.PAS, CureDiseaseAffects.
    private bool CureDisease()
    {
        if (First is not { } target)
        {
            return false;
        }

        State.EffectLock = 1;
        var cured = Cure(target, Disease);
        if (Cure(target, Weakening))
        {
            cured = true;
            Drop(target, Diseased);
            Drop(target, Helpless);
        }

        if (Cure(target, MummyDisease))
        {
            cured = true;
            Drop(target, MummyRot);
        }

        State.EffectLock = 0;
        return cured;
    }

    // Each effect of the target may go: 50 percent, 5 more for each level above the effect's and 2 less for each below.
    // DECIDED (user, 2026-12-29): OVL22.PAS, CastDispelMagic takes the first target on every pass; each target is taken, as
    // in the Krynn games.
    private void CastDispelMagic()
    {
        State.AreaSpellActive = 1;
        var level = Level;
        for (var pass = 0; pass < State.SpellTargets.Count; pass++)
        {
            if (State.SpellTargets[pass] is not { } target)
            {
                continue;
            }

            var dispelled = false;
            foreach (var effect in target.Member.Effects.ToList())
            {
                if (effect.Strength == 255)
                {
                    continue;
                }

                var own = effect.Strength & 0x0F;
                var chance = unchecked((byte)(level > own ? (level - own) * 5 + 50 : 50 - (own - level) * 2));
                if (effects.Roll(1, 100) <= chance)
                {
                    effects.RemoveEffect(target, effect.Id, effect);
                    dispelled = true;
                }
            }

            if (dispelled)
            {
                effects.Messages.NameAnimation(target, true, "is affected");
            }
        }
    }

    private void CastRemoveCurse()
    {
        if (First is not { } target)
        {
            return;
        }

        if (Cure(target, BestowedCurse))
        {
            effects.Messages.NameAnimation(target, true, "is un-cursed");
        }
        else if (UncurseItem(target))
        {
            effects.Messages.NameAnimation(target, true, "'s item is un-cursed");
        }
    }

    private void CastMonsterHaste()
    {
        if (First is { } target && !Cure(target, Slowed))
        {
            ResolveCurrent(0, "is Speedy");
        }
    }

    // It cures poison, or else disease, or else heals 1d4 + 8.
    private void CastMonsterHeal()
    {
        if (First is not { } target)
        {
            return;
        }

        if (Cure(target, Poisoned))
        {
            State.EffectLock = 1;
            Drop(target, PoisonAid);
            State.EffectLock = 0;
        }
        else if (!CureDisease())
        {
            Heal(effects.Roll(1, 4) + 8, ShowHealed);
        }
    }

    // OVL22.PAS, CastRestoration: one drained level comes back, in the class whose next level is cheapest.
    // SOURCE DEFECT (C# requirement): with no class that can take it, the source advances whatever class a stale local
    // names; none does here.
    private void CastRestoration()
    {
        if (First is not { } target || target.Member.DrainedLevels == 0)
        {
            return;
        }

        var member = target.Member;
        var hitPoints = (byte)(member.LostHitPoints / member.DrainedLevels);
        member.MaximumHitPoints += hitPoints;
        member.CurrentHitPoints += hitPoints;
        member.RolledHitPoints += hitPoints;
        member.LostHitPoints -= hitPoints;
        member.DrainedLevels--;

        var highest = 13;
        var cheapest = 10_000_000;
        CharacterClass? restored = null;
        foreach (var which in Enum.GetValues<CharacterClass>().Where(which => (int)which < PoolCharacter.ClassCount))
        {
            int level = member.Level(which);
            var experience = level > 0 ? PoolTraining.NextLevel(which, level) : 0;
            if (level > 0 && level <= highest && experience > 0 && experience < cheapest && !PoolTraining.Capped(member, which))
            {
                (highest, restored, cheapest) = (level, which, experience);
            }
        }

        if (restored is { } which2)
        {
            member.ClassLevels[(int)which2]++;
            member.Experience = Math.Max(member.Experience, cheapest);
            ClassStatistics.Recalculate(member);
        }

        effects.Messages.CreatureMessage(target, "is restored", true);
    }
}
