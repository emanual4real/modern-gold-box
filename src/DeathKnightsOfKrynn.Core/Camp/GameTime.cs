using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>What the rest shows and asks (the screens fill this in); gametime.pas:CampRest's drawing and key reads.</summary>
public interface ICampRestHost
{
    /// <summary>GameTime.DisplayRestTime(highlight): the rest time on the message line, the selected field in white (0 for none).</summary>
    void ShowRestTime(int highlight);

    /// <summary>A key is waiting (GameIo.InputPending).</summary>
    bool InputPending { get; }

    /// <summary>The "stop resting?" question.</summary>
    bool ConfirmStop();

    /// <summary>CampRestMenu: true when the player chooses Rest (it edits the rest time through <see cref="GameTime.ApplyRestMenuChoice"/>).</summary>
    bool RestMenu();

    /// <summary>A spell was memorized or scribed: Magic.PrintCastSpellMsg(creature, memorizedText or scribedText, spell).</summary>
    void SpellPrepared(RoundCreature creature, bool scribed, byte spell);

    /// <summary>A day of rest healed: "The Whole Party Is Healed", a redraw of the party when anyone was healed, and a pause.</summary>
    void PartyHealed(bool anyHealed);

    /// <summary>The rest was interrupted: the message and a pause.</summary>
    void Interrupted();
}

/// <summary>The clock's nine keys CampRestMenu sees as extended keys.</summary>
public enum RestMenuKey
{
    Up,
    Down,
    Left,
    Right,
    Escape,
    Other,
}

/// <summary>
/// Where the clock and the moons live when the game keeps them in its memory (zone0^.clock, the moon counters and phases): a slot is 0..6
/// for the clock, 7..9 for the moons' day counters and 10..12 for their phases.
/// </summary>
public interface IClockBacking
{
    byte Read(int slot);

    void Write(int slot, byte value);
}

/// <summary>The three moons: GDVars.zone0^.ecl day counters and the phases (gametime.pas:ClockDisplay).</summary>
public sealed class MoonCalendar
{
    private static readonly byte[] Limit = [8, 1, 6];
    private static readonly byte[] SymbolBase = [21, 13, 17];
    private static readonly byte[] Column = [8, 19, 30];

    public byte[] Counter { get; } = new byte[3];

    public byte[] Phase { get; } = new byte[3];

    /// <summary>zone0^.ecl[robeOrder + $4CF8] (camp.pas:355): the phases at $4CF9..$4CFB, then the day counters at $4CFC; 0 beyond.</summary>
    public byte RobeMoon(int robeOrder) => robeOrder switch
    {
        >= 1 and <= 3 => Phase[robeOrder - 1],
        >= 4 and <= 6 => Counter[robeOrder - 4],
        _ => 0,
    };

    /// <summary>Steps each moon: at its limit the counter restarts and the phase steps through 0..3, and the symbol is drawn in the top border.</summary>
    /// <param name="drawSymbol">Put8x8Sym(column, 0, symbol + 256): the border redraw.</param>
    // Unimplemented: the border redraw is the callback; none is made without one.
    public void Step(Action<int, int>? drawSymbol = null)
    {
        for (var moon = 0; moon < 3; moon++)
        {
            if (Counter[moon] >= Limit[moon])
            {
                Phase[moon] = Phase[moon] >= 3 ? (byte)0 : (byte)(Phase[moon] + 1);
                drawSymbol?.Invoke(Column[moon], Phase[moon] + SymbolBase[moon] + 256);
                Counter[moon] = 0;
            }
            else
            {
                Counter[moon]++;
            }
        }
    }
}

/// <summary>
/// gametime.pas (DKK): the clock (rounds, minutes, tens of minutes, hours, days, months, years), timing out the party's effects, and
/// camp's rest (CampRest in five-minute steps, healing, spell memorizing and scribing, interruptions).
/// </summary>
/// <param name="engine">Removes effects that time out, and rolls the interruption.</param>
/// <param name="party">The party in list order (partyHead onward).</param>
public sealed class GameTime(EffectEngine? engine, IReadOnlyList<RoundCreature> party)
{
    /// <summary>
    /// When set, <see cref="AdvanceTime"/> reads the clock and moons from it first and writes them back, so the game's own memory is
    /// the one clock (zone0^.clock is the source's only clock).
    /// </summary>
    public IClockBacking? Backing { get; set; }

    private void LoadBacking()
    {
        if (Backing is null)
        {
            return;
        }

        for (var i = 0; i < 7; i++)
        {
            Clock[i] = Backing.Read(i);
        }

        for (var i = 0; i < 3; i++)
        {
            Moons.Counter[i] = Backing.Read(7 + i);
            Moons.Phase[i] = Backing.Read(10 + i);
        }
    }

    private void StoreBacking()
    {
        if (Backing is null)
        {
            return;
        }

        for (var i = 0; i < 7; i++)
        {
            Backing.Write(i, Clock[i]);
        }

        for (var i = 0; i < 3; i++)
        {
            Backing.Write(7 + i, Moons.Counter[i]);
            Backing.Write(10 + i, Moons.Phase[i]);
        }
    }

    /// <summary>gdconsts.pas:clockUnitScale (DKK).</summary>
    public static readonly int[] UnitScale = [10, 10, 6, 24, 30, 12, 256];

    /// <summary>zone0^.clock (bytes in the zone; AdvanceTime works on Word copies, types.pas TClock, line 503).</summary>
    public byte[] Clock { get; } = new byte[7];

    /// <summary>GDVars.restTime.</summary>
    public ushort[] RestTime { get; } = new ushort[7];

    public MoonCalendar Moons { get; } = new();

    /// <summary>GDVars.effectsRunning[1..]: whether a member has an effect that is still running (1 per member).</summary>
    public bool[] EffectsRunning { get; } = new bool[32];

    /// <summary>GDVars.interfaceState = CAMPING.</summary>
    public bool Camping { get; set; }

    /// <summary>GDVars.agePassFlag.</summary>
    public bool AgePass { get; set; }

    /// <summary>GDVars.campRestActive.</summary>
    public bool CampRestActive { get; set; }

    /// <summary>GDVars.healTicks.</summary>
    public int HealTicks { get; set; }

    /// <summary>GDVars.restTicks.</summary>
    public int RestTicks { get; set; }

    /// <summary>GDVars.spellPrepTimers[1..].</summary>
    public byte[] SpellPrepTimers { get; } = new byte[32];

    /// <summary>zone1^.restPeriod: five-minute steps between interruption rolls (0 never).</summary>
    public byte RestPeriod { get; set; }

    /// <summary>zone1^.interruptPct.</summary>
    public byte InterruptPercent { get; set; }

    /// <summary>The border redraw of the moons.</summary>
    public Action<int, int>? DrawMoonSymbol { get; set; }

    /// <summary>
    /// gametime.pas:ValidateClock (144-163): carries each unit into the next; a day carry steps the moons. The year has nothing above it:
    /// once it reaches 256, every call ages each party member a year and clears agePassFlag, and the year is never reduced.
    /// </summary>
    // SOURCE DEFECT: gametime.pas:154-162 age the party on every call once the year is 256 or more (the year is never reduced); the zone
    // keeps the year as a Byte, so it comes back as 0 after the call that reached 256.
    public void ValidateClock(ushort[] clock)
    {
        for (var i = 0; i <= 6; i++)
        {
            if (clock[i] < UnitScale[i])
            {
                continue;
            }

            if (i != 6)
            {
                clock[i + 1]++;
                clock[i] = unchecked((ushort)(clock[i] - UnitScale[i]));
                if (i == 3)
                {
                    Moons.Step(DrawMoonSymbol);
                }
            }
            else
            {
                foreach (var member in party)
                {
                    member.Character = member.Character with
                    {
                        Identity = member.Character.Identity with { Age = unchecked((ushort)(member.Character.Identity.Age + 1)) },
                    };
                }

                AgePass = false;
            }
        }
    }

    /// <summary>gametime.pas:ValidateRestTime (166-): normalizes the rest time, folds its months into days and caps it at 99 days.</summary>
    public void ValidateRestTime()
    {
        ValidateClock(RestTime);
        if (RestTime[5] > 0)
        {
            RestTime[4] = unchecked((ushort)(RestTime[4] + UnitScale[4] * RestTime[5]));
            RestTime[5] = 0;
            if (RestTime[4] > 99)
            {
                RestTime[4] = 99;
            }
        }
    }

    /// <summary>gametime.pas:AdvanceTime (176-): the clock one unit at a time, then the party's timed effects age by the same span.</summary>
    public void AdvanceTime(byte amount, int unit)
    {
        LoadBacking();
        var clock = Clock.Select(value => (ushort)value).ToArray();
        for (var step = 1; step <= amount; step++)
        {
            clock[unit]++;
            ValidateClock(clock);
        }

        for (var i = 0; i < 7; i++)
        {
            Clock[i] = unchecked((byte)clock[i]);
        }

        StoreBacking();
        TimeOutEffects(amount, unit);
    }

    /// <summary>
    /// gametime.pas:TimeOutEffects (64-): takes the span (in rounds, at most 10 at a time) off every running effect; an effect whose time
    /// runs out is removed, and a duration of 0 never runs out. After a removal the walk resumes from the first effect, or from the one that
    /// followed the removed effect.
    /// </summary>
    // SOURCE DEFECT: gametime.pas:111-118 after removing the second effect the walk restarts at the first, which is then aged again
    // in the same step (as well as the ones after it); ported as it is.
    // SOURCE DEFECT (C# requirement): gametime.pas:93-95 read the next of the first effect of a member with no effects (nil); nothing is read.
    // Unimplemented: with no effect engine (the exploration view has none yet) effects do not time out while the party walks.
    public void TimeOutEffects(byte count, int unit)
    {
        if (engine is null)
        {
            return;
        }

        if (!Camping)
        {
            Array.Fill(EffectsRunning, true);
        }
        else
        {
            var found = false;
            var i = 1;
            do
            {
                if (EffectsRunning[i])
                {
                    found = true;
                }

                i++;
            }
            while (!found && i <= party.Count);
            if (!found)
            {
                return;
            }
        }

        var total = (ushort)count;
        for (var u = unit; u > 1; u--)
        {
            total = unchecked((ushort)(UnitScale[u - 1] * total));
        }

        while (total > 0)
        {
            var step = total > 10 ? (byte)10 : (byte)total;
            for (var member = 0; member < party.Count; member++)
            {
                if (EffectsRunning[member + 1])
                {
                    AgeMember(party[member], member + 1, step);
                }
            }

            total = total > 10 ? (ushort)(total - 10) : (ushort)0;
        }
    }

    private void AgeMember(RoundCreature creature, int slot, byte step)
    {
        EffectsRunning[slot] = false;
        var list = creature.Character.Effects;
        var e = 0;
        var prev = list.Count > 0 ? list[0] : null;
        var tail = list.Count > 0 ? list[^1] : null;
        var done = false;
        while (e < creature.Character.Effects.Count && !done)
        {
            var effects = creature.Character.Effects;
            var node = effects[e];
            if (ReferenceEquals(node, tail))
            {
                done = true;
            }

            if (node.Duration == 0)
            {
                e++;
            }
            else if (step < node.Duration)
            {
                var aged = node with { Duration = (ushort)(node.Duration - step) };
                EffectEngine.ReplaceNode(creature, node, aged);
                if (ReferenceEquals(node, tail))
                {
                    tail = aged;
                }

                if (ReferenceEquals(node, prev))
                {
                    prev = aged;
                }

                EffectsRunning[slot] = true;
                e++;
            }
            else
            {
                var next = e;
                engine!.RemoveEffect(creature, node.Id, node);
                var after = creature.Character.Effects;
                e = prev is not null && after.Count > 0 && ReferenceEquals(prev, after[0]) ? 0 : next;
            }

            // prev is the node before e (or the first when e is the first).
            var current = creature.Character.Effects;
            if (current.Count == 0)
            {
                prev = null;
                continue;
            }

            var p = 0;
            while (p < current.Count && p != e && p + 1 != e)
            {
                p++;
            }

            prev = p < current.Count ? current[p] : current[^1];
        }

        for (; e < creature.Character.Effects.Count; e++)
        {
            if (creature.Character.Effects[e].Duration > 0)
            {
                EffectsRunning[slot] = true;
            }
        }
    }

    /// <summary>
    /// gametime.pas:DecrementRestTime (197-): takes a span off the rest time, borrowing from the larger components; with nothing left to
    /// borrow the rest time is cleared. Nothing happens when no days, hours or minutes are left.
    /// </summary>
    public void DecrementRestTime(byte count, int unit)
    {
        if (RestTime[4] == 0 && RestTime[3] == 0 && RestTime[2] == 0 && RestTime[1] == 0)
        {
            return;
        }

        while (count > RestTime[unit])
        {
            var j = unit + 1;
            while (RestTime[j] == 0 && j < 5)
            {
                j++;
            }

            if (j == 5)
            {
                Array.Clear(RestTime);
                count = 0;
            }
            else
            {
                for (var k = j; k >= unit + 1; k--)
                {
                    RestTime[k]--;
                    RestTime[k - 1] = unchecked((ushort)(RestTime[k - 1] + UnitScale[k - 1]));
                }
            }
        }

        RestTime[unit] = unchecked((ushort)(RestTime[unit] - count));
        ValidateRestTime();
    }

    /// <summary>gametime.pas:TwoDigitStr (225-): at least two digits, the first two kept.</summary>
    public static string TwoDigitStr(ushort value)
    {
        var text = ((byte)value) < 10 ? "0" + (byte)value : ((byte)value).ToString();
        return text.Length > 2 ? text[..2] : text;
    }

    /// <summary>gametime.pas:DisplayRestTime (236-) text: days, hours, minutes as "dd:hh:mm" (tens of minutes and minutes share two digits).</summary>
    public string RestTimeText() =>
        $"{TwoDigitStr(RestTime[4])}:{TwoDigitStr(RestTime[3])}:{TwoDigitStr(unchecked((ushort)(10 * RestTime[2] + RestTime[1])))}";

    /// <summary>
    /// gametime.pas:CampRestMenu (259-)'s choices: 1 Days, 2 Hours, 3 Mins pick the field (4, 3, 2); 4 Add and 5 Subtract change it
    /// (minutes move by five); 0 is Rest and 6 leaves. An extended key maps to 4 (up), 5 (down), 255 (left or right, ignored) or 6.
    /// </summary>
    /// <returns>The new selected field; the rest time is changed in place.</returns>
    public int ApplyRestMenuChoice(int choice, int selected)
    {
        switch (choice)
        {
            case 1:
                return 4;
            case 2:
                return 3;
            case 3:
                return 2;
            case 4:
                if (selected == 2)
                {
                    RestTime[1] = unchecked((ushort)(RestTime[1] + 5));
                }
                else
                {
                    RestTime[selected]++;
                }

                ValidateRestTime();
                break;
            case 5:
                if (selected == 2)
                {
                    DecrementRestTime(5, 1);
                }
                else
                {
                    DecrementRestTime(1, selected);
                }

                ValidateRestTime();
                break;
        }

        return selected;
    }

    /// <summary>The choice an extended key makes in the rest menu.</summary>
    public static int ExtendedKeyChoice(RestMenuKey key) => key switch
    {
        RestMenuKey.Up => 4,
        RestMenuKey.Down => 5,
        RestMenuKey.Left or RestMenuKey.Right => 255,
        _ => 6,
    };

    /// <summary>
    /// gametime.pas:CheckRestingHeal (307-): counts one five-minute step; once a day (288) of them has passed, each member gets a hit
    /// point back.
    /// </summary>
    public void CheckRestingHeal(bool interactive, ICampRestHost host)
    {
        HealTicks++;
        if (HealTicks < 288)
        {
            return;
        }

        var healed = false;
        foreach (var member in party)
        {
            if (engine!.RestoreHitPoints(member, 1, false))
            {
                healed = true;
            }
        }

        if (interactive)
        {
            host.ShowRestTime(0);
        }

        host.PartyHealed(healed);
        HealTicks = 0;
    }

    private static int LevelOf(byte spell) => SpellTable.Get((byte)(spell & 0x7F))?.Level ?? 0;

    /// <summary>
    /// gametime.pas:CheckMemorizeDone (334-): the first pending memorized spell (bit 7) is marked memorized and announced when
    /// <paramref name="done"/> is false (then it is set), or its level is returned when it is true; 0 while campRestActive is set.
    /// </summary>
    // SOURCE DEFECT: gametime.pas:344-356 the loop ends only when a level was found, which the finishing form never sets, so one call
    // finishes every pending spell, not the first; ported as it is.
    public byte CheckMemorizeDone(RoundCreature creature, ref bool done, ICampRestHost host)
    {
        if (CampRestActive)
        {
            return 0;
        }

        byte level = 0;
        var character = creature.Character;
        if (character.Spells is { } block && character.Enabled)
        {
            var memorized = block.Memorized.OrderBy(m => m.Slot).ToList();
            for (var i = 0; i < memorized.Count && level == 0; i++)
            {
                if (!memorized[i].Pending)
                {
                    continue;
                }

                if (done)
                {
                    level = (byte)LevelOf(memorized[i].Spell);
                }
                else
                {
                    var fixedSpell = memorized[i] with { Pending = false };
                    creature.Character = creature.Character with
                    {
                        Spells = block with { Memorized = [.. block.Memorized.Select(m => m.Slot == fixedSpell.Slot ? fixedSpell : m)] },
                    };
                    block = creature.Character.Spells!;
                    host.SpellPrepared(creature, false, fixedSpell.Spell);
                    done = true;
                }
            }
        }

        return level;
    }

    /// <summary>
    /// gametime.pas:CheckScribeDone (366-): the same for a scroll spell being scribed: it is learned, taken off the scroll and announced,
    /// or its level is returned.
    /// </summary>
    // SOURCE DEFECT: gametime.pas:366-405 while campRestActive is set the function exits without setting its result (0 here, which C#
    // requires); and the loops end only when a level was found, so one finishing call scribes every pending scroll spell.
    // SOURCE DEFECT (C# requirement): gametime.pas:392-396 go on to the next item after RemoveSpellFromScroll has freed a used-up
    // scroll; here the item now at that place is next.
    public byte CheckScribeDone(RoundCreature creature, ref bool done, ICampRestHost host)
    {
        if (CampRestActive)
        {
            return 0;
        }

        byte level = 0;
        if (creature.Character.Spells is null)
        {
            return 0;
        }

        var index = 0;
        while (index < creature.Character.Items.Count && level == 0)
        {
            var advance = true;
            var scroll = creature.Character.Items[index];
            if (ItemRules.ItemReadable(scroll))
            {
                for (var j = 0; j < 3 && level == 0; j++)
                {
                    scroll = creature.Character.Items[index];
                    var entry = scroll.ScrollSpells is { } list && j < list.Count ? list[j] : null;
                    if (entry is null || !entry.Pending || entry.Spell == 0)
                    {
                        continue;
                    }

                    if (done)
                    {
                        level = (byte)LevelOf(entry.Spell);
                    }
                    else
                    {
                        var spell = (byte)(entry.Spell & 0x7F);
                        var known = creature.Character.Spells!.Known.ToArray();
                        known[spell - 1] = 1;
                        creature.Character = creature.Character with { Spells = creature.Character.Spells with { Known = known } };
                        var count = creature.Character.Items.Count;
                        creature.Character = ScrollRules.RemoveSpellFromScroll(creature.Character, scroll, spell);
                        host.SpellPrepared(creature, true, spell);
                        done = true;
                        if (creature.Character.Items.Count < count)
                        {
                            advance = false;
                            break;
                        }
                    }
                }
            }

            if (advance)
            {
                index++;
            }
        }

        return level;
    }

    /// <summary>
    /// gametime.pas:AdvanceSpellPrep (407-): counts down each member's spell-preparation timer; when it runs out and the member's
    /// preparation wait is over, the next spell being scribed or else memorized is finished and the timer restarts at three times a level.
    /// </summary>
    public void AdvanceSpellPrep(ICampRestHost host)
    {
        for (var i = 0; i < party.Count; i++)
        {
            var member = party[i];
            if (SpellPrepTimers[i + 1] > 0)
            {
                SpellPrepTimers[i + 1]--;
            }

            if (SpellPrepTimers[i + 1] == 0 && member.Character.SpellPreparation == 0)
            {
                var done = false;
                var level = CheckScribeDone(member, ref done, host);
                if (level == 0)
                {
                    level = CheckMemorizeDone(member, ref done, host);
                }

                SpellPrepTimers[i + 1] = unchecked((byte)(level * 3));
            }
        }
    }

    /// <summary>
    /// gametime.pas:AdvanceSpellPrepBase (432-): counts rest steps; every twelfth, each member's preparation wait drops by one, and at
    /// zero the member's timer starts at three times the level of the next spell to scribe or memorize.
    /// </summary>
    public void AdvanceSpellPrepBase(ref byte tick, ICampRestHost host)
    {
        tick++;
        if (tick < 12)
        {
            return;
        }

        tick = 0;
        for (var i = 0; i < party.Count; i++)
        {
            var member = party[i];
            if (member.Character.SpellPreparation > 0)
            {
                member.Character = member.Character with { SpellPreparation = (short)(member.Character.SpellPreparation - 1) };
                if (member.Character.SpellPreparation == 0)
                {
                    var done = true;
                    var level = CheckScribeDone(member, ref done, host);
                    if (level == 0)
                    {
                        level = CheckMemorizeDone(member, ref done, host);
                    }

                    SpellPrepTimers[i + 1] = unchecked((byte)(level * 3));
                }
            }
        }
    }

    private bool RestLeft => RestTime[4] > 0 || RestTime[3] > 0 || RestTime[2] > 0 || RestTime[1] > 0;

    /// <summary>
    /// gametime.pas:CampRest (480-): rests the party for the rest time in five-minute steps: each advances the clock, heals once a day,
    /// carries spell memorizing and scribing forward and, once per rest period of the zone, rolls its interruption chance. Interactive
    /// runs the menu and the key check.
    /// </summary>
    /// <returns>True when a wandering encounter interrupted the rest.</returns>
    // Unimplemented: GDVars.noBorder and the clearing of the message rows around the rest (the screens do it).
    public bool CampRest(bool interactive, ICampRestHost host)
    {
        var interrupted = false;
        BeginRest(interactive, host);
        var stop = interactive && !host.RestMenu();
        while (!stop && RestLeft)
        {
            if (interactive && host.InputPending)
            {
                host.ShowRestTime(0);
                if (host.ConfirmStop())
                {
                    stop = true;
                }
            }

            if (stop)
            {
                continue;
            }

            if (RestStep(interactive, host))
            {
                stop = true;
                interrupted = true;
            }
        }

        return interrupted;
    }

    private byte restTick;
    private int restCount;

    /// <summary>The start of gametime.pas:CampRest (460-476): the spell preparation timers and the running effects are reset.</summary>
    public void BeginRest(bool interactive, ICampRestHost host)
    {
        Array.Clear(SpellPrepTimers);
        Array.Fill(EffectsRunning, true);
        restTick = 0;
        restCount = 0;
        if (interactive)
        {
            host.ShowRestTime(0);
        }
    }

    /// <summary>True while any of the rest time's days, hours or minutes is left (gametime.pas:CampRest's loop condition).</summary>
    public bool RestRemaining => RestLeft;

    /// <summary>
    /// One pass of gametime.pas:CampRest's loop (494-532): five minutes of rest, with the day's healing, the spell preparation and the
    /// roll for an interruption.
    /// </summary>
    /// <returns>True when a wandering encounter interrupted the rest.</returns>
    public bool RestStep(bool interactive, ICampRestHost host)
    {
        DecrementRestTime(5, 1);
        restCount++;
        if (interactive && restCount >= 5)
        {
            host.ShowRestTime(0);
            restCount = 0;
        }

        AdvanceTime(5, 1);
        CheckRestingHeal(interactive, host);
        AdvanceSpellPrep(host);
        AdvanceSpellPrepBase(ref restTick, host);
        if (RestPeriod > 0)
        {
            RestTicks++;
            if (RestTicks >= RestPeriod)
            {
                RestTicks = 0;
                if (engine!.Roll(1, 100) <= InterruptPercent)
                {
                    host.ShowRestTime(0);
                    host.Interrupted();
                    return true;
                }
            }
        }

        return false;
    }
}
