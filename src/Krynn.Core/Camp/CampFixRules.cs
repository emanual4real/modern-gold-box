namespace Krynn.Core.Camp;

/// <summary>The memorized spells Fix uses without casting them: each one counts for its cure (camp.pas:RollMemorizedCures).</summary>
public enum FixCure
{
    CureLightWounds,
    CureSeriousWounds,
    CureCriticalWounds,
    Heal,
    NeutralizePoison,
    RaiseDead,
    RemoveCurse,
    StoneToFlesh,
    CureBlindness,
}

/// <summary>One party member as Fix sees it; the game answers from its own character and effect records.</summary>
public interface IFixMember
{
    /// <summary>The member can cast: its status is Okay and it has a spell block.</summary>
    bool CanCast { get; }

    /// <summary>Its Wisdom is above 3; a lower score gives it no Fix slots (compare/camp.md CA-3).</summary>
    bool WisdomAboveThree { get; }

    /// <summary>Maximum less current hit points (negative when the current exceeds the maximum, as the source's unsigned arithmetic sees it).</summary>
    int MissingHitPoints { get; }

    /// <summary>The spell slots of a class (0 cleric, 1 druid, 3 magic-user) and level, 0 when it has none.</summary>
    int Slots(int castClass, int level);

    /// <summary>The cures among its memorized spells that are not still waiting to be memorized.</summary>
    IReadOnlyList<FixCure> MemorizedCures { get; }

    bool IsRaisable { get; }

    bool IsStoned { get; }

    bool IsCursed { get; }

    bool IsPoisoned { get; }

    bool IsFeebleminded { get; }

    bool IsBlind { get; }

    /// <summary>Restores hit points; false when something stops it.</summary>
    bool Heal(int amount);

    /// <summary>Heal on a feebleminded member: removes the feeblemind and any blindness.</summary>
    void CureFeeblemindedness();

    void StoneToFlesh();

    void NeutralizePoison();

    void RaiseDead();

    void RemoveCurse();

    void CureBlindness();
}

/// <summary>What Fix needs from the game around its rules: dice, the rest, and the messages.</summary>
public interface IFixHost
{
    /// <summary>Rolls count dice of the given sides.</summary>
    int Roll(int count, int sides);

    /// <summary>Sets the rest time to the minutes (days, hours and minutes).</summary>
    void SetRestTime(int minutes);

    /// <summary>Keeps the rest time; the returned action puts it back.</summary>
    Action SaveRestTime();

    /// <summary>Rests the rest time without the menu, with spell preparation suspended; true when something interrupts the rest.</summary>
    bool Rest();

    /// <summary>CharHlp.PrintCreatureMessage(member, text, 10, True): a message about a member.</summary>
    void Announce(IFixMember member, string text);

    /// <summary>The party and the position line are drawn again.</summary>
    void Redraw();
}

/// <summary>
/// camp.pas:CampFixMenu (CoK 969-1130, DKK 926-1293) and its nested routines: when the party is missing hit points or a member needs a cure,
/// rolls what the memorized cure spells heal, rests the time the slots take, heals the party, applies the cures, and rests again for the
/// rest of the cures. Only the rules are here; the game supplies its members and the rest.
/// </summary>
// DECIDED (user, 2026-12-24, compare/camp.md CA-1 to CA-4, CA-D1 to CA-D9): both games use DKK's Fix (CoK camp.pas:969-1130 heals hit points only).
public sealed class CampFixRules(IReadOnlyList<IFixMember> party, IFixHost host)
{
    public const string HealedMessage = "is healed";
    public const string FleshMessage = "is changed back to flesh";
    public const string DetoxifiedMessage = "is detoxified";
    public const string RaisedMessage = "has been raised from the dead";
    public const string CurseMessage = "is relieved of a curse";
    public const string SightMessage = "regains sight";

    private const int Cleric = 0;
    private const int Druid = 1;
    private const int Mage = 3;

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

    /// <summary>camp.pas:PartyHitPointsMissing: the party's total missing hit points.</summary>
    public ushort PartyHitPointsMissing()
    {
        ushort total = 0;
        foreach (var member in party)
        {
            total = unchecked((ushort)(total + member.MissingHitPoints));
        }

        return total;
    }

    /// <summary>camp.pas:RollMemorizedCures: the healing of the party's memorized cure spells into the pool, and the other memorized cures counted.</summary>
    public void RollMemorizedCures()
    {
        ushort rolled = 0;
        foreach (var member in party)
        {
            if (!member.CanCast)
            {
                continue;
            }

            foreach (var cure in member.MemorizedCures)
            {
                switch (cure)
                {
                    // DECIDED (user, 2026-12-23, Fix; CA-D1, copying CoK camp.pas:984-1002): DKK camp.pas:965 rolls 2d8+1 for Cure Light Wounds as for
                    // Cure Serious, though the spell heals 1d8 (magic.pas:1313); CoK rolls 1d8 for it in Fix, and so does the port.
                    case FixCure.CureLightWounds:
                        rolled = unchecked((ushort)(rolled + host.Roll(1, 8)));
                        break;
                    case FixCure.CureSeriousWounds:
                        rolled = unchecked((ushort)(rolled + host.Roll(2, 8) + 1));
                        break;
                    case FixCure.CureCriticalWounds:
                        rolled = unchecked((ushort)(rolled + host.Roll(3, 8) + 3));
                        break;
                    case FixCure.Heal:
                        rolled = unchecked((ushort)(rolled + host.Roll(4, 8) + 5));
                        HealCount++;
                        break;
                    case FixCure.NeutralizePoison:
                        NeutralizePoisonCount++;
                        break;
                    case FixCure.RaiseDead:
                        RaiseDeadCount++;
                        break;
                    case FixCure.RemoveCurse:
                        RemoveCurseCount++;
                        break;
                    case FixCure.StoneToFlesh:
                        StoneToFleshCount++;
                        break;
                    case FixCure.CureBlindness:
                        CureBlindnessCount++;
                        break;
                }
            }
        }

        HealPool = unchecked((ushort)(HealPool + rolled));
    }

    /// <summary>camp.pas:RollCureSlots: a cure roll for each counted cure slot into the healing pool (the low byte of each count).</summary>
    public void RollCureSlots()
    {
        ushort rolled = 0;
        for (var i = 1; i <= (byte)CureLightSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + host.Roll(1, 8)));
        }

        for (var i = 1; i <= (byte)CureSeriousSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + host.Roll(2, 8) + 1));
        }

        for (var i = 1; i <= (byte)CureCriticalSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + host.Roll(3, 8) + 3));
        }

        for (var i = 1; i <= (byte)HealSlots; i++)
        {
            rolled = unchecked((ushort)(rolled + host.Roll(4, 8) + 3));
        }

        HealPool = unchecked((ushort)(HealPool + rolled));
    }

    /// <summary>camp.pas:ComputeFixTime: sets the rest time to the cure slots' time, cut when less is needed.</summary>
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
            if (member.CanCast && member.WisdomAboveThree)
            {
                var light = (ushort)member.Slots(Cleric, 1);
                CureLightSlots += light;
                clericLight = (ushort)(15 * light);
                var druid = (ushort)member.Slots(Druid, 2);
                CureLightSlots += druid;
                druidLight = (ushort)(30 * druid);
                var seriousSlots = (ushort)member.Slots(Cleric, 4);
                CureSeriousSlots += seriousSlots;
                serious = (ushort)(60 * seriousSlots);
                var criticalSlots = (ushort)member.Slots(Cleric, 5);
                CureCriticalSlots += criticalSlots;
                critical = (ushort)(75 * criticalSlots);
                var healSlots = (ushort)member.Slots(Cleric, 6);
                HealSlots += healSlots;
                heal = (ushort)(90 * healSlots);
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

        host.SetRestTime(maximum);
    }

    /// <summary>camp.pas:ComputeCureTime: counts the casters' slots for the other cures and sets the rest time to what the cures needed take.</summary>
    public void ComputeCureTime()
    {
        foreach (var member in party)
        {
            if (!member.CanCast)
            {
                continue;
            }

            HealCount += (ushort)member.Slots(Cleric, 6);
            StoneToFleshCount += (ushort)member.Slots(Mage, 6);
            RaiseDeadCount += (ushort)member.Slots(Cleric, 5);
            NeutralizePoisonCount += (ushort)member.Slots(Cleric, 4);
            RemoveCurseCount += (ushort)member.Slots(Mage, 4);
            RemoveCurseCount += (ushort)member.Slots(Cleric, 3);
            CureBlindnessCount += (ushort)member.Slots(Cleric, 3);
        }

        var minutes = Smaller(HealCount, FeeblemindedCount) * 90
            + Smaller(StoneToFleshCount, PetrifiedCount) * 90
            + Smaller(RaiseDeadCount, ResurrectionCount) * 75
            + Smaller(NeutralizePoisonCount, PoisonedCount) * 60
            + Smaller(CureBlindnessCount, BlindCount) * 45
            + Smaller(RemoveCurseCount, CursedCount) * 45;
        host.SetRestTime((ushort)minutes);
    }

    /// <summary>camp.pas:HealParty: spends the healing pool on each member in party order, up to its missing hit points.</summary>
    public void HealParty()
    {
        foreach (var member in party)
        {
            if (member.MissingHitPoints > 0)
            {
                var needed = (ushort)member.MissingHitPoints;
                if (needed > HealPool)
                {
                    needed = HealPool;
                }

                if (needed > 0 && member.Heal(needed) && needed <= HealPool)
                {
                    HealPool -= needed;
                }
            }
        }
    }

    /// <summary>camp.pas:CountCureNeeds: counts the members needing each cure: dead, stoned, cursed, poisoned, feebleminded and otherwise blind.</summary>
    public void CountCureNeeds()
    {
        ResurrectionCount = CursedCount = BlindCount = FeeblemindedCount = PoisonedCount = PetrifiedCount = 0;
        foreach (var member in party)
        {
            if (member.IsRaisable)
            {
                ResurrectionCount++;
            }

            if (member.IsStoned)
            {
                PetrifiedCount++;
            }

            if (member.IsCursed)
            {
                CursedCount++;
            }

            if (member.IsPoisoned)
            {
                PoisonedCount++;
            }

            if (member.IsFeebleminded)
            {
                FeeblemindedCount++;
            }
            else if (member.IsBlind)
            {
                BlindCount++;
            }
        }
    }

    /// <summary>camp.pas:CureStatusEffects: applies the counted cures to each member: heal, flesh, poison, raise dead, curse and sight.</summary>
    // DECIDED (user, 2026-12-23, Fix; CA-D3): camp.pas:1214-1219 cure blindness removes the current character's blindness and says it of the
    // current character, not the blind member's, and never uses up a cure; the port cures the blind member and uses up a cure.
    public void CureStatusEffects()
    {
        foreach (var member in party)
        {
            var healed = false;
            if (HealCount > 0 && member.IsFeebleminded)
            {
                member.CureFeeblemindedness();
                healed = true;
                host.Announce(member, HealedMessage);
                HealCount--;
            }

            if (StoneToFleshCount > 0 && member.IsStoned)
            {
                member.StoneToFlesh();
                host.Announce(member, FleshMessage);
                StoneToFleshCount--;
            }

            if (NeutralizePoisonCount > 0 && member.IsPoisoned)
            {
                member.NeutralizePoison();
                host.Announce(member, DetoxifiedMessage);
                NeutralizePoisonCount--;
            }

            // DECIDED (user, 2026-12-23, Fix; CA-D6): camp.pas:1179-1180 skip a half-elf here although CountCureNeeds (1242) counts it, so Fix charged
            // rest time for a raising it never did; a half-elf is raised.
            if (RaiseDeadCount > 0 && member.IsRaisable)
            {
                member.RaiseDead();
                host.Announce(member, RaisedMessage);
                RaiseDeadCount--;
            }

            if (RemoveCurseCount > 0 && member.IsCursed)
            {
                member.RemoveCurse();
                host.Announce(member, CurseMessage);
                RemoveCurseCount--;
            }

            if (!healed && CureBlindnessCount > 0 && member.IsBlind)
            {
                member.CureBlindness();
                host.Announce(member, SightMessage);
                CureBlindnessCount--;
            }
        }
    }

    private Action? restoreRestTime;

    /// <summary>
    /// The start of camp.pas:CampFixMenu: counts what the party needs and rolls the memorized cures. Returns false when nothing is to be done:
    /// in an anti-magic area, or with no hit points missing and no cure needed. Otherwise the rest time is set for the healing rest, which the
    /// caller then rests (<see cref="FinishHealingRest"/> follows it).
    /// </summary>
    // DECIDED (user, 2026-12-24, CA-4): Fix does nothing in an anti-magic area, as DKK camp.pas:1252 (CoK camp.pas:969-1130 works there).
    public bool Begin(bool antiMagic)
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
        restoreRestTime = host.SaveRestTime();
        ComputeFixTime();
        return true;
    }

    /// <summary>The healing rest was not interrupted: the slots' cures roll, the party is cured and healed, and the second rest's time is set.</summary>
    public void FinishHealingRest()
    {
        RollCureSlots();
        CureStatusEffects();
        HealParty();
        host.Redraw();
        restoreRestTime?.Invoke();
        CountCureNeeds();
        ComputeCureTime();
    }

    /// <summary>The second rest was not interrupted: the cures that rest paid for are applied and the rest time put back.</summary>
    public void FinishCureRest()
    {
        CureStatusEffects();
        host.Redraw();
        restoreRestTime?.Invoke();
    }

    /// <summary>camp.pas:CampFixMenu: the whole Fix, resting through <see cref="IFixHost.Rest"/>.</summary>
    /// <returns>True when a rest was interrupted.</returns>
    public bool Run(bool antiMagic)
    {
        if (!Begin(antiMagic))
        {
            return false;
        }

        if (host.Rest())
        {
            return true;
        }

        FinishHealingRest();
        if (host.Rest())
        {
            return true;
        }

        FinishCureRest();
        return false;
    }

    private static ushort Smaller(ushort a, ushort b) => b < a ? b : a;
}
