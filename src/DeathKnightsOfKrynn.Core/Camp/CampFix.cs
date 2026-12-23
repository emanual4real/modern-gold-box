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
/// camp.pas:CampFixMenu (926-) and its nested routines: when the party has hit points missing, rolls what its members' memorized cures will
/// heal, rests the time they take, and if not interrupted heals the party and applies the other memorized cures, resting again for those.
/// </summary>
/// <param name="engine">Rolls the cures and takes effects off.</param>
/// <param name="time">The clock and the rest.</param>
/// <param name="party">The party in list order.</param>
/// <param name="current">GDVars.currentCharacter.</param>
public sealed class CampFix(EffectEngine engine, GameTime time, IReadOnlyList<RoundCreature> party, RoundCreature current)
{
    public const string HealedMessage = "is healed";
    public const string FleshMessage = "is changed back to flesh";
    public const string DetoxifiedMessage = "is detoxified";
    public const string RaisedMessage = "has been raised from the dead";
    public const string CurseMessage = "is relieved of a curse";
    public const string SightMessage = "regains sight";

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

    // The Word counters of the nested routines (they live in CampFixMenu).
    public ushort HealPool { get; private set; }

    public ushort CureLightSlots { get; private set; }

    public ushort CureSeriousSlots { get; private set; }

    public ushort CureCriticalSlots { get; private set; }

    public ushort HealSlots { get; private set; }

    public ushort RaiseDeadCount { get; private set; }

    public ushort ResurrectionCount { get; private set; }

    public ushort RemoveCurseCount { get; private set; }

    public ushort CursedCount { get; private set; }

    public ushort CureBlindnessCount { get; private set; }

    public ushort BlindCount { get; private set; }

    public ushort HealCount { get; private set; }

    public ushort FeeblemindedCount { get; private set; }

    public ushort NeutralizePoisonCount { get; private set; }

    public ushort PoisonedCount { get; private set; }

    public ushort StoneToFleshCount { get; private set; }

    public ushort PetrifiedCount { get; private set; }

    private static bool CanCast(RoundCreature member) => member.Character.Status == CreatureStatus.Okay && member.Character.Spells is not null;

    private static bool Has(RoundCreature member, byte effect) => CharacterRules.HasEffect(member.Character, effect) is not null;

    /// <summary>camp.pas:PartyHitPointsMissing (1001-): the party's total missing hit points.</summary>
    public ushort PartyHitPointsMissing()
    {
        ushort total = 0;
        foreach (var member in party)
        {
            total = unchecked((ushort)(total + (member.Character.HitPoints.Maximum - member.Character.HitPoints.Current)));
        }

        return total;
    }

    /// <summary>camp.pas:RollMemorizedCures (954-): the healing of the party's memorized cure spells into the pool, and the other memorized cures counted.</summary>
    public void RollMemorizedCures()
    {
        ushort rolled = 0;
        foreach (var member in party)
        {
            if (!CanCast(member))
            {
                continue;
            }

            foreach (var spell in CampRules.MemorizedBytes(member.Character.Spells!))
            {
                switch (spell)
                {
                    // DECIDED (user, 2026-12-23, Fix; CA-D1, copying CoK camp.pas:984-1002): DKK camp.pas:965 rolls 2d8+1 for Cure Light Wounds (3) as for
                    // Cure Serious (58), though the spell heals 1d8 (magic.pas:1313); CoK rolls 1d8 for it in Fix, and so does the port.
                    case 3:
                        rolled = unchecked((ushort)(rolled + engine.Roll(1, 8)));
                        break;
                    case 58:
                        rolled = unchecked((ushort)(rolled + engine.Roll(2, 8) + 1));
                        break;
                    case 71:
                        rolled = unchecked((ushort)(rolled + engine.Roll(3, 8) + 3));
                        break;
                    case 53:
                        rolled = unchecked((ushort)(rolled + engine.Roll(4, 8) + 5));
                        HealCount++;
                        break;
                    case 67:
                        NeutralizePoisonCount++;
                        break;
                    case 75:
                        RaiseDeadCount++;
                        break;
                    case 43 or 89:
                        RemoveCurseCount++;
                        break;
                    case 66:
                        StoneToFleshCount++;
                        break;
                    case 37:
                        CureBlindnessCount++;
                        break;
                }
            }
        }

        HealPool = unchecked((ushort)(HealPool + rolled));
    }

    /// <summary>camp.pas:RollCureSlots (984-): a cure roll for each counted cure slot into the healing pool (the low byte of each count).</summary>
    public void RollCureSlots()
    {
        ushort rolled = 0;
        for (var i = 1; i <= (byte)CureLightSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + engine.Roll(1, 8)));
        }

        for (var i = 1; i <= (byte)CureSeriousSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + engine.Roll(2, 8) + 1));
        }

        for (var i = 1; i <= (byte)CureCriticalSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + engine.Roll(3, 8) + 3));
        }

        for (var i = 1; i <= (byte)HealSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + engine.Roll(4, 8) + 3));
        }

        HealPool = unchecked((ushort)(HealPool + rolled));
    }

    /// <summary>camp.pas:ComputeFixTime (1015-): sets the rest time to the cure slots' time, cut when less is needed.</summary>
    // SOURCE DEFECT (C# requirement): camp.pas:1019-1031 never set `score` before adding to it (an uninitialized Word); it starts at 0.
    // DECIDED (user, 2026-12-23, Fix; CA-D8): camp.pas:1038-1066 keep the minutes of the previous caster for a member who cannot cast (they are set
    // only inside the test), so the score is added again; the minutes start at 0 for each member here, so only real casters count.
    // SOURCE DEFECT (C# requirement): camp.pas:1074-1077 divide by a Byte that wraps to 0 when the score is 256 times the missing hit points; the
    // time is then not cut.
    public void ComputeFixTime()
    {
        CureLightSlots = CureSeriousSlots = CureCriticalSlots = HealSlots = 0;
        ushort score = 0, maximum = 0;
        foreach (var member in party)
        {
            ushort characterMinutes = 0, clericLight = 0, druidLight = 0, serious = 0, critical = 0, heal = 0;
            if (CanCast(member) && member.Character.Abilities[(int)AbilityIndex.Wisdom].Current > 3)
            {
                var block = member.Character.Spells!;
                var light = CampRules.Slots(block, 0, 1);
                CureLightSlots += light;
                clericLight = (ushort)(15 * light);
                var druid = CampRules.Slots(block, 1, 2);
                CureLightSlots += druid;
                druidLight = (ushort)(30 * druid);
                CureSeriousSlots += CampRules.Slots(block, 0, 4);
                serious = (ushort)(60 * CampRules.Slots(block, 0, 4));
                CureCriticalSlots += CampRules.Slots(block, 0, 5);
                critical = (ushort)(75 * CampRules.Slots(block, 0, 5));
                HealSlots += CampRules.Slots(block, 0, 6);
                heal = (ushort)(90 * CampRules.Slots(block, 0, 6));
            }

            if (clericLight > 0)
            {
                characterMinutes = 240;
                score += 27;
            }

            if (druidLight > 0)
            {
                characterMinutes = 240;
                score += 27;
            }

            if (serious + critical > 0)
            {
                characterMinutes = 360;
                score += (ushort)(critical > 0 ? 78 : 34);
            }

            if (heal > 0)
            {
                characterMinutes = 480;
                score += 90;
            }

            characterMinutes = unchecked((ushort)(characterMinutes + clericLight + druidLight + serious + critical + heal));
            if (maximum < characterMinutes)
            {
                maximum = characterMinutes;
            }
        }

        var missing = PartyHitPointsMissing();
        if (missing == 0)
        {
            // DECIDED (user, 2026-12-23, Fix; CA-D2): the source never gets here with nothing missing (camp.pas:1261, and :1075 would divide by 0);
            // with no hit points to heal the healing stage takes no time.
            maximum = 0;
        }
        else if (missing < score)
        {
            var divisor = unchecked((byte)(score / missing));
            if (divisor != 0)
            {
                maximum = (ushort)(maximum / divisor);
            }
        }

        CampRules.SetRestTime(time.RestTime, maximum);
    }

    /// <summary>camp.pas:ComputeCureTime (1086-): counts the casters' slots for the other cures and sets the rest time to what the cures needed take.</summary>
    public void ComputeCureTime()
    {
        foreach (var member in party)
        {
            if (!CanCast(member))
            {
                continue;
            }

            var block = member.Character.Spells!;
            HealCount += CampRules.Slots(block, 0, 6);
            StoneToFleshCount += CampRules.Slots(block, 3, 6);
            RaiseDeadCount += CampRules.Slots(block, 0, 5);
            NeutralizePoisonCount += CampRules.Slots(block, 0, 4);
            RemoveCurseCount += CampRules.Slots(block, 3, 4);
            RemoveCurseCount += CampRules.Slots(block, 0, 3);
            CureBlindnessCount += CampRules.Slots(block, 0, 3);
        }

        var minutes = CampRules.Smaller(HealCount, FeeblemindedCount) * 90
            + CampRules.Smaller(StoneToFleshCount, PetrifiedCount) * 90
            + CampRules.Smaller(RaiseDeadCount, ResurrectionCount) * 75
            + CampRules.Smaller(NeutralizePoisonCount, PoisonedCount) * 60
            + CampRules.Smaller(CureBlindnessCount, BlindCount) * 45
            + CampRules.Smaller(RemoveCurseCount, CursedCount) * 45;
        CampRules.SetRestTime(time.RestTime, (ushort)minutes);
    }

    /// <summary>camp.pas:HealParty (1118-): spends the healing pool on each member in party order, up to its missing hit points.</summary>
    public void HealParty()
    {
        foreach (var member in party)
        {
            var hp = member.Character.HitPoints;
            if (hp.Maximum > hp.Current)
            {
                var needed = (ushort)(hp.Maximum - hp.Current);
                if (needed > HealPool)
                {
                    needed = HealPool;
                }

                if (needed > 0 && engine.RestoreHitPoints(member, unchecked((byte)needed), false) && needed <= HealPool)
                {
                    HealPool -= needed;
                }
            }
        }
    }

    /// <summary>camp.pas:CountCureNeeds (1229-): counts the members needing each cure: dead, stoned, cursed, poisoned, feebleminded and otherwise blind.</summary>
    public void CountCureNeeds()
    {
        ResurrectionCount = CursedCount = BlindCount = FeeblemindedCount = PoisonedCount = PetrifiedCount = 0;
        foreach (var member in party)
        {
            var character = member.Character;
            if (character.Status == CreatureStatus.Dead && (int)character.Identity.Race > (int)Race.QualinestiElf)
            {
                ResurrectionCount++;
            }

            if (character.Status == CreatureStatus.Stoned)
            {
                PetrifiedCount++;
            }

            if (Has(member, Cursed))
            {
                CursedCount++;
            }

            if (Has(member, Poisoned))
            {
                PoisonedCount++;
            }

            if (Has(member, Feebleminded))
            {
                FeeblemindedCount++;
            }
            else if (Has(member, Blind))
            {
                BlindCount++;
            }
        }
    }

    private void RemoveLocked(RoundCreature member, params byte[] effects)
    {
        engine.State.EffectLock = 1;
        foreach (var effect in effects)
        {
            engine.RemoveEffect(member, effect);
        }

        engine.State.EffectLock = 0;
    }

    /// <summary>camp.pas:CureStatusEffects (1137-): applies the counted cures to each member: heal, flesh, poison, raise dead, curse and sight.</summary>
    // DECIDED (user, 2026-12-23, Fix; CA-D3): camp.pas:1214-1219 cure blindness removes the current character's blindness and says it of the
    // current character, not the blind member's, and never uses up a cure; the port cures the blind member and uses up a cure.
    public void CureStatusEffects(ICampFixHost host)
    {
        foreach (var member in party)
        {
            var healed = false;
            if (HealCount > 0 && Has(member, Feebleminded))
            {
                engine.RemoveEffect(member, Feebleminded);
                if (Has(member, Blind))
                {
                    engine.RemoveEffect(member, Blind);
                }

                healed = true;
                host.Announce(member, HealedMessage);
                HealCount--;
            }

            if (StoneToFleshCount > 0 && member.Character.Status == CreatureStatus.Stoned)
            {
                member.Character.Status = CreatureStatus.Okay;
                member.Character.Enabled = true;
                member.Character.HitPoints.Current = 1;
                host.Announce(member, FleshMessage);
                StoneToFleshCount--;
            }

            if (NeutralizePoisonCount > 0 && Has(member, Poisoned))
            {
                if (member.Character.HitPoints.Current == 0)
                {
                    member.Character.HitPoints.Current = 1;
                }

                RemoveLocked(member, Poisoned, SlowPoisonEnd, SlowPoisonHit);
                member.Character.Enabled = true;
                member.Character.Status = CreatureStatus.Okay;
                host.Announce(member, DetoxifiedMessage);
                NeutralizePoisonCount--;
            }

            // DECIDED (user, 2026-12-23, Fix; CA-D6): camp.pas:1179-1180 skip a half-elf here although CountCureNeeds (1242) counts it, so Fix charged
            // rest time for a raising it never did; a half-elf is raised.
            if (RaiseDeadCount > 0 && member.Character.Status == CreatureStatus.Dead
                && (int)member.Character.Identity.Race > (int)Race.QualinestiElf)
            {
                Raise(member);
                host.Announce(member, RaisedMessage);
                RaiseDeadCount--;
            }

            if (RemoveCurseCount > 0 && Has(member, Cursed))
            {
                host.RemoveCurse(member);
                host.Announce(member, CurseMessage);
                RemoveCurseCount--;
            }

            if (!healed && CureBlindnessCount > 0 && Has(member, Blind))
            {
                engine.RemoveEffect(member, Blind);
                host.Announce(member, SightMessage);
                CureBlindnessCount--;
            }
        }
    }

    private void Raise(RoundCreature member)
    {
        RemoveLocked(member, Poisoned);
        var character = member.Character;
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

        member.Character.Abilities = abilities;
        member.Character.HitPoints = hp;
        member.Character.Status = CreatureStatus.Okay;
        member.Character.Enabled = true;
    }

    /// <summary>
    /// camp.pas:CampFixMenu (1252-): the whole Fix. With the area's anti-magic flag set nothing happens.
    /// </summary>
    /// <returns>True when a rest was interrupted.</returns>
    // Unimplemented: nothing is drawn here: the redraws are <see cref="ICampFixHost.Redraw"/>.
    public bool Run(bool antiMagic, ICampFixHost host)
    {
        if (antiMagic)
        {
            return false;
        }

        RaiseDeadCount = RemoveCurseCount = CureBlindnessCount = HealCount = NeutralizePoisonCount = StoneToFleshCount = 0;
        HealPool = 0;
        // DECIDED (user, 2026-12-23, Fix; CA-D2): camp.pas:1261 runs the Fix only when hit points are missing, so a party at full hit points gets
        // no condition cures (a petrified member, a poisoned one); the port also runs it when a member needs a condition cured.
        CountCureNeeds();
        var needsCure = ResurrectionCount + CursedCount + BlindCount + FeeblemindedCount + PoisonedCount + PetrifiedCount > 0;
        if (PartyHitPointsMissing() == 0 && !needsCure)
        {
            return false;
        }

        RollMemorizedCures();
        var saved = (ushort[])time.RestTime.Clone();
        ComputeFixTime();
        time.CampRestActive = true;
        var interrupted = time.CampRest(false, host);
        time.CampRestActive = false;
        if (interrupted)
        {
            return true;
        }

        RollCureSlots();
        CureStatusEffects(host);
        HealParty();
        host.Redraw();
        saved.CopyTo(time.RestTime, 0);
        CountCureNeeds();
        ComputeCureTime();
        time.CampRestActive = true;
        interrupted = time.CampRest(false, host);
        time.CampRestActive = false;
        if (!interrupted)
        {
            CureStatusEffects(host);
            host.Redraw();
            saved.CopyTo(time.RestTime, 0);
        }

        return interrupted;
    }
}
