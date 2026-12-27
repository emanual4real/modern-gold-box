using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using Krynn.Core.Time;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>What a rest shows (the screens fill this in); gametime.pas:CampRest's messages.</summary>
public interface ICampRestHost
{
    /// <summary>GameTime.DisplayRestTime(0): the rest time on the message line.</summary>
    void ShowRestTime();

    /// <summary>A spell was memorized or scribed: Magic.PrintCastSpellMsg(creature, memorizedText or scribedText, spell).</summary>
    void SpellPrepared(RoundCreature creature, bool scribed, byte spell);

    /// <summary>A day of rest healed: "The Whole Party Is Healed", a redraw of the party when anyone was healed, and a pause.</summary>
    void PartyHealed(bool anyHealed);

    /// <summary>The rest was interrupted: the message and a pause.</summary>
    void Interrupted();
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

    /// <summary>zone0^.clock (bytes in the zone; AdvanceTime works on Word copies, types.pas TClock, line 503).</summary>
    public byte[] Clock { get; } = new byte[7];

    private Krynn.Core.Time.RestTime? rest;

    /// <summary>GDVars.restTime, as the Rest menu edits it; a carry out of its hours steps the moons.</summary>
    public Krynn.Core.Time.RestTime Rest => rest ??= new(() => Moons.Step(DrawMoonSymbol));

    /// <summary>The components of <see cref="Rest"/>.</summary>
    public ushort[] RestTime => Rest.Components;

    /// <summary>The three moons (Krynn.Core); DKK's border symbols are 277, 269 and 273 (gametime.pas ClockDisplay: base + 256).</summary>
    public MoonCalendar Moons { get; } = new([277, 269, 273]);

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

    /// <summary>zone1^.restPeriod: five-minute steps between interruption rolls (0 never).</summary>
    public byte RestPeriod { get; set; }

    /// <summary>zone1^.interruptPct.</summary>
    public byte InterruptPercent { get; set; }

    /// <summary>The border redraw of the moons.</summary>
    public Action<int, int>? DrawMoonSymbol { get; set; }

    /// <summary>
    /// gametime.pas:ValidateClock (144-163): carries each unit into the next (the shared <see cref="GameClock.Validate"/>); a day carry
    /// steps the moons, and a year of 256 ages the party and wraps.
    /// </summary>
    public void ValidateClock(ushort[] clock)
    {
        var advance = GameClock.Validate(clock);
        for (long day = 0; day < advance.HourCarries; day++)
        {
            Moons.Step(DrawMoonSymbol);
        }

        if (advance.YearBoundaryCrossings > 0)
        {
            foreach (var member in party)
            {
                member.Character.Identity.Age = unchecked((ushort)(member.Character.Identity.Age + 1));
            }

            // gametime.pas:161 clears agePassFlag.
            AgePass = false;
            foreach (var member in party)
            {
                member.Character.AgedSinceFight = false;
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

    /// <summary>gametime.pas:TimeOutEffects (64-139), the walk both games share (<see cref="EffectAging"/>).</summary>
    // Without an engine (a host that has none) effects do not time out; the script machine now always gives it one.
    public void TimeOutEffects(byte count, int unit)
    {
        if (engine is null)
        {
            return;
        }

        // effectsRunning is indexed from 1, as in the source.
        EffectAging.TimeOut(
            Camping,
            EffectsRunning.AsSpan(1, party.Count),
            count,
            unit,
            (member, step) => EffectAging.Age(new MemberEffects(engine, party[member]), step));
    }

    private sealed class MemberEffects(EffectEngine engine, RoundCreature creature) : IAgingEffects<Effect>
    {
        public IReadOnlyList<Effect> Nodes => creature.Character.Effects;

        public int Duration(Effect node) => node.Duration;

        public Effect Shorten(Effect node, byte step)
        {
            var aged = node.With(_w => { _w.Duration = (ushort)(node.Duration - step); });
            EffectEngine.ReplaceNode(creature, node, aged);
            return aged;
        }

        public void Expire(Effect node) => engine.RemoveEffect(creature, node.Id, node);
    }

    private bool CountHealingStep()
    {
        HealTicks++;
        if (HealTicks < 288)
        {
            return false;
        }

        HealTicks = 0;
        return true;
    }

    private byte RollPercent() => engine!.Roll(1, 100);

    private bool HealEveryone()
    {
        var healed = false;
        foreach (var member in party)
        {
            if (engine!.RestoreHitPoints(member, 1, false))
            {
                healed = true;
            }
        }

        return healed;
    }

    /// <summary>gametime.pas:CheckMemorizeDone (334-359), the rule both games share (<see cref="SpellFinishing"/>).</summary>
    public byte CheckMemorizeDone(RoundCreature creature, ref bool done, ICampRestHost host) =>
        SpellFinishing.Memorize(new Caster(creature, host), CampRestActive, creature.Character.Enabled, ref done);

    /// <summary>gametime.pas:CheckScribeDone (366-402), the same for a scroll spell being scribed.</summary>
    public byte CheckScribeDone(RoundCreature creature, ref bool done, ICampRestHost host) =>
        SpellFinishing.Scribe(new Caster(creature, host), CampRestActive, ref done);

    // A character without a spell block prepares nothing (gametime.pas:344, 376).
    private sealed class Caster(RoundCreature creature, ICampRestHost host) : IPreparingCaster<byte, Item>
    {
        public IReadOnlyList<(int Slot, byte Spell)> PendingMemorized() =>
            creature.Character.Spells is { } block
                ? [.. block.Memorized.Where(m => m.Pending).OrderBy(m => m.Slot).Select(m => (m.Slot, m.Spell))]
                : [];

        public void Memorize(int slot)
        {
            var block = creature.Character.Spells!;
            var finished = block.Memorized.First(m => m.Slot == slot).With(_w => { _w.Pending = false; });
            creature.Character.Spells = block.With(_w => { _w.Memorized = [.. block.Memorized.Select(m => m.Slot == slot ? finished : m)]; });
            host.SpellPrepared(creature, false, finished.Spell);
        }

        public IReadOnlyList<Item> ReadableScrolls() =>
            creature.Character.Spells is null ? [] : [.. creature.Character.Items.Where(ItemRules.ItemReadable)];

        public bool TryGetScribing(Item scroll, int entry, out byte spell)
        {
            var held = scroll.ScrollSpells is { } list && entry < list.Count ? list[entry] : null;
            spell = held?.Spell ?? 0;
            return held is { Pending: true } && held.Spell != 0;
        }

        public Item? Scribe(Item scroll, byte spell)
        {
            var number = (byte)(spell & 0x7F);
            var known = creature.Character.Spells!.Known.ToArray();
            known[number - 1] = 1;
            creature.Character.Spells.Known = known;
            var items = creature.Character.Items;
            var at = 0;
            while (!ReferenceEquals(items[at], scroll))
            {
                at++;
            }

            var count = items.Count;
            ScrollRules.RemoveSpellFromScroll(creature.Character, scroll, number);
            host.SpellPrepared(creature, true, number);
            // A changed scroll is a new item in the old one's place.
            return creature.Character.Items.Count < count ? null : creature.Character.Items[at];
        }

        public byte Level(byte spell) => (byte)(SpellTable.Get((byte)(spell & 0x7F))?.Level ?? 0);
    }

    private IReadOnlyList<RoundCreature> Members => party;

    private bool RestLeft => RestTime[4] > 0 || RestTime[3] > 0 || RestTime[2] > 0 || RestTime[1] > 0;

    private readonly RestProgress progress = new();

    /// <summary>The start of gametime.pas:CampRest (460-476): the spell preparation timers and the running effects are reset.</summary>
    public void BeginRest()
    {
        progress.Begin();
        Array.Fill(EffectsRunning, true);
    }

    /// <summary>True while any of the rest time's days, hours or minutes is left (gametime.pas:CampRest's loop condition).</summary>
    public bool RestRemaining => RestLeft;

    /// <summary>
    /// One pass of gametime.pas:CampRest's loop (494-532): five minutes of rest, with the day's healing, the spell preparation and the
    /// roll for an interruption.
    /// </summary>
    /// <returns>True when a wandering encounter interrupted the rest.</returns>
    public bool RestStep(bool interactive, ICampRestHost host) =>
        progress.Step(new RestingParty(this, host), interactive);

    private sealed class RestingParty(GameTime time, ICampRestHost host) : ModernGoldBox.Core.Camp.IRestingParty
    {
        public int MemberCount => time.Members.Count;

        public int PreparationWait(int member) => time.Members[member].Character.SpellPreparation;

        public void SetPreparationWait(int member, int wait) => time.Members[member].Character.SpellPreparation = (short)wait;

        public byte CheckScribeDone(int member, ref bool done) => time.CheckScribeDone(time.Members[member], ref done, host);

        public byte CheckMemorizeDone(int member, ref bool done) => time.CheckMemorizeDone(time.Members[member], ref done, host);

        public void CountDownRestTime() => time.Rest.Decrement(5, 1);

        public void ShowRestTime() => host.ShowRestTime();

        public void AdvanceClock() => time.AdvanceTime(5, 1);

        public bool CountHealingStep() => time.CountHealingStep();

        public bool HealEveryone() => time.HealEveryone();

        public void AnnounceHealing(bool anyHealed) => host.PartyHealed(anyHealed);

        public int RestPeriod => time.RestPeriod;

        public int RestTicks
        {
            get => time.RestTicks;
            set => time.RestTicks = value;
        }

        public int InterruptPercent => time.InterruptPercent;

        public int RollPercent() => time.RollPercent();

        public void AnnounceInterruption() => host.Interrupted();
    }
}
