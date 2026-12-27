using Krynn.Core.Camp;

using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>What Fix shows and uses outside the rules.</summary>
public interface ICampFixHost : ICampRestHost
{
    /// <summary>CharHlp.PrintCreatureMessage(creature, text, 10, True): a message about a member, with a pause.</summary>
    void Announce(RoundCreature creature, string text);

    /// <summary>CharHlp.DisplayParty and PrintMiscInfo after a heal.</summary>
    void Redraw();

    /// <summary>Magic.SpellRemoveCurse on the member (GDVars.spellTargetState.targets[1] is set to it first).</summary>
    void RemoveCurse(RoundCreature creature);
}

/// <summary>
/// camp.pas:CampFixMenu (926-) for DKK: <see cref="CampFixRules"/> over DKK's characters, effects and clock. The rules are Krynn's, shared with CoK
/// (DECIDED user, 2026-12-24, compare/camp.md CA-1 to CA-4); what this class holds is how a DKK member is asked and changed.
/// </summary>
/// <param name="engine">Rolls the cures and takes effects off.</param>
/// <param name="time">The clock and the rest.</param>
/// <param name="party">The party in list order.</param>
/// <param name="current">GDVars.currentCharacter.</param>
public sealed class CampFix
{
    public const string HealedMessage = CampFixRules.HealedMessage;
    public const string FleshMessage = CampFixRules.FleshMessage;
    public const string DetoxifiedMessage = CampFixRules.DetoxifiedMessage;
    public const string RaisedMessage = CampFixRules.RaisedMessage;
    public const string CurseMessage = CampFixRules.CurseMessage;
    public const string SightMessage = CampFixRules.SightMessage;

    private readonly CampFixRules rules;
    private readonly Bridge bridge;

    public CampFix(EffectEngine engine, GameTime time, IReadOnlyList<RoundCreature> party, RoundCreature current)
    {
        _ = current;
        bridge = new Bridge(engine, time);
        rules = new CampFixRules([.. party.Select(member => new Member(member, engine, bridge))], bridge);
    }

    public ushort HealPool => rules.HealPool;

    public ushort CureLightSlots => rules.CureLightSlots;

    public ushort CureSeriousSlots => rules.CureSeriousSlots;

    public ushort CureCriticalSlots => rules.CureCriticalSlots;

    public ushort HealSlots => rules.HealSlots;

    public ushort RaiseDeadCount => rules.RaiseDeadCount;

    public ushort ResurrectionCount => rules.ResurrectionCount;

    public ushort RemoveCurseCount => rules.RemoveCurseCount;

    public ushort CursedCount => rules.CursedCount;

    public ushort CureBlindnessCount => rules.CureBlindnessCount;

    public ushort BlindCount => rules.BlindCount;

    public ushort HealCount => rules.HealCount;

    public ushort FeeblemindedCount => rules.FeeblemindedCount;

    public ushort NeutralizePoisonCount => rules.NeutralizePoisonCount;

    public ushort PoisonedCount => rules.PoisonedCount;

    public ushort StoneToFleshCount => rules.StoneToFleshCount;

    public ushort PetrifiedCount => rules.PetrifiedCount;

    public ushort PartyHitPointsMissing() => rules.PartyHitPointsMissing();

    public void RollMemorizedCures() => rules.RollMemorizedCures();

    public void RollCureSlots() => rules.RollCureSlots();

    public void ComputeFixTime() => rules.ComputeFixTime();

    public void ComputeCureTime() => rules.ComputeCureTime();

    public void HealParty() => rules.HealParty();

    public void CountCureNeeds() => rules.CountCureNeeds();

    public void CureStatusEffects(ICampFixHost host)
    {
        bridge.Screen = host;
        rules.CureStatusEffects();
    }

    /// <summary>The start of camp.pas:CampFixMenu; false when there is nothing to do, else the healing rest's time is set.</summary>
    public bool Begin(bool antiMagic) => rules.Begin(antiMagic);

    /// <summary>Fix after an uninterrupted healing rest; the second rest's time is set.</summary>
    public void FinishHealingRest(ICampFixHost host)
    {
        bridge.Screen = host;
        rules.FinishHealingRest();
    }

    /// <summary>Fix after an uninterrupted second rest.</summary>
    public void FinishCureRest(ICampFixHost host)
    {
        bridge.Screen = host;
        rules.FinishCureRest();
    }

    /// <summary>camp.pas:CampFixMenu (1252-): the whole Fix. With the area's anti-magic flag set nothing happens.</summary>
    /// <returns>True when a rest was interrupted.</returns>
    // Unimplemented: nothing is drawn here: the redraws are <see cref="ICampFixHost.Redraw"/>.
    public bool Run(bool antiMagic, ICampFixHost host)
    {
        bridge.Screen = host;
        return rules.Run(antiMagic);
    }

    // The clock, the dice and the screen as the shared rules ask for them.
    private sealed class Bridge(EffectEngine engine, GameTime time) : IFixHost
    {
        public ICampFixHost? Screen { get; set; }

        public int Roll(int count, int sides) => engine.Roll((byte)count, (byte)sides);

        public void SetRestTime(int minutes) => CampRules.SetRestTime(time.RestTime, (ushort)minutes);

        public Action SaveRestTime()
        {
            var saved = (ushort[])time.RestTime.Clone();
            return () => saved.CopyTo(time.RestTime, 0);
        }

        public bool Rest()
        {
            time.CampRestActive = true;
            var interrupted = time.CampRest(false, Screen!);
            time.CampRestActive = false;
            return interrupted;
        }

        public void Announce(IFixMember member, string text) => Screen!.Announce(((Member)member).Creature, text);

        public void Redraw() => Screen!.Redraw();
    }

    private sealed class Member(RoundCreature creature, EffectEngine engine, Bridge bridge) : IFixMember
    {
        private const byte Blind = 33;
        private const byte Poisoned = 55;
        private const byte SlowPoisonHit = 15;
        private const byte SlowPoisonEnd = 22;
        private const byte Feebleminded = 61;
        // DECIDED (user, 2026-12-23, Fix; CA-D4): camp.pas:1213 and 1244 look for C_Effect.CURSED (36); the port had 43, so it never found a cursed member.
        private const byte Cursed = 36;
        private const int Fighter = 2;
        private const int Paladin = 3;
        private const int Ranger = 4;
        private const int Knight = 7;

        public RoundCreature Creature => creature;

        public bool CanCast => creature.Character.Status == CreatureStatus.Okay && creature.Character.Spells is not null;

        public bool WisdomAboveThree => creature.Character.Abilities[(int)AbilityIndex.Wisdom].Current > 3;

        public int MissingHitPoints => creature.Character.HitPoints.Maximum - creature.Character.HitPoints.Current;

        public int Slots(int castClass, int level) => CampRules.Slots(creature.Character.Spells!, castClass, level);

        public IReadOnlyList<FixCure> MemorizedCures
        {
            get
            {
                var cures = new List<FixCure>();
                foreach (var spell in CampRules.MemorizedBytes(creature.Character.Spells!))
                {
                    switch (spell)
                    {
                        case 3:
                            cures.Add(FixCure.CureLightWounds);
                            break;
                        case 58:
                            cures.Add(FixCure.CureSeriousWounds);
                            break;
                        case 71:
                            cures.Add(FixCure.CureCriticalWounds);
                            break;
                        case 53:
                            cures.Add(FixCure.Heal);
                            break;
                        case 67:
                            cures.Add(FixCure.NeutralizePoison);
                            break;
                        case 75:
                            cures.Add(FixCure.RaiseDead);
                            break;
                        case 43 or 89:
                            cures.Add(FixCure.RemoveCurse);
                            break;
                        case 66:
                            cures.Add(FixCure.StoneToFlesh);
                            break;
                        case 37:
                            cures.Add(FixCure.CureBlindness);
                            break;
                    }
                }

                return cures;
            }
        }

        public bool IsRaisable => creature.Character.Status == CreatureStatus.Dead && (int)creature.Character.Identity.Race > (int)Race.QualinestiElf;

        public bool IsStoned => creature.Character.Status == CreatureStatus.Stoned;

        public bool IsCursed => Has(Cursed);

        public bool IsPoisoned => Has(Poisoned);

        public bool IsFeebleminded => Has(Feebleminded);

        public bool IsBlind => Has(Blind);

        public bool Heal(int amount) => engine.RestoreHitPoints(creature, unchecked((byte)amount), false);

        public void CureFeeblemindedness()
        {
            engine.RemoveEffect(creature, Feebleminded);
            if (Has(Blind))
            {
                engine.RemoveEffect(creature, Blind);
            }
        }

        public void StoneToFlesh()
        {
            creature.Character.Status = CreatureStatus.Okay;
            creature.Character.Enabled = true;
            creature.Character.HitPoints.Current = 1;
        }

        public void NeutralizePoison()
        {
            if (creature.Character.HitPoints.Current == 0)
            {
                creature.Character.HitPoints.Current = 1;
            }

            RemoveLocked(Poisoned, SlowPoisonEnd, SlowPoisonHit);
            creature.Character.Enabled = true;
            creature.Character.Status = CreatureStatus.Okay;
        }

        public void RemoveCurse() => bridge.Screen!.RemoveCurse(creature);

        public void CureBlindness() => engine.RemoveEffect(creature, Blind);

        public void RaiseDead()
        {
            RemoveLocked(Poisoned);
            var character = creature.Character;
            var abilities = character.Abilities.ToArray();
            var constitution = abilities[(int)AbilityIndex.Constitution];
            if (constitution.Current > 0)
            {
                abilities[(int)AbilityIndex.Constitution] = constitution.With(_w => { _w.Current = (byte)(constitution.Current - 1); });
            }

            var con = abilities[(int)AbilityIndex.Constitution].Current;
            var hp = character.HitPoints.With(_w => { _w.Current = 1; });
            var bonus = hp.Maximum > hp.BaseMaximum ? (byte)(hp.Maximum - hp.BaseMaximum) : (byte)0;
            var divisor = 0;
            var levels = character.Progression.ClassLevels;
            // DECIDED (user, 2026-12-23, Fix; CA-D5): camp.pas:1193 counts classes 0 to 6 and skips Knight (7), so a single-class Knight loses the
            // whole Constitution bonus; CoK's temple.pas:241 counts 0 to 7. The port counts Knight.
            if (con >= 14)
            {
                for (var index = 0; index <= Knight; index++)
                {
                    if (levels[index] > 0)
                    {
                        if (index is Fighter or Paladin or Ranger)
                        {
                            divisor += (con - 14) * levels[index];
                        }
                        else if (con > 15)
                        {
                            divisor += levels[index] * 2;
                        }
                        else
                        {
                            divisor += levels[index];
                        }
                    }
                }

                if (divisor > 0)
                {
                    bonus = (byte)(bonus / divisor);
                }

                if (con < 17 || levels[Fighter] > 0 || levels[Knight] > 0 || levels[Paladin] > 0)
                {
                    hp = hp.With(_w => { _w.Maximum = unchecked((byte)(hp.Maximum - bonus)); });
                }
            }

            creature.Character.Abilities = abilities;
            creature.Character.HitPoints = hp;
            creature.Character.Status = CreatureStatus.Okay;
            creature.Character.Enabled = true;
        }

        private bool Has(byte effect) => CharacterRules.HasEffect(creature.Character, effect) is not null;

        private void RemoveLocked(params byte[] effects)
        {
            engine.State.EffectLock = 1;
            foreach (var effect in effects)
            {
                engine.RemoveEffect(creature, effect);
            }

            engine.State.EffectLock = 0;
        }
    }
}
