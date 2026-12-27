using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampRestProcess
{
    private readonly CampSession session;
    private readonly CampSpellPreparation preparation;
    private readonly IRandom random;
    private readonly byte[] preparationTimers =
        new byte[Party.MaximumMembers];
    private readonly bool fixRest;
    private byte baseTick;
    private int stepsShown;
    private bool stopped;

    public CampRestProcess(
        CampSession session,
        CampSpellPreparation preparation,
        IRandom random,
        bool interactive,
        bool fixRest = false)
    {
        this.fixRest = fixRest;
        this.session = session ??
            throw new ArgumentNullException(nameof(session));
        this.preparation = preparation ??
            throw new ArgumentNullException(nameof(preparation));
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        Interactive = interactive;
        session.BeginRest();
    }

    public bool Interactive { get; }

    public bool Interrupted { get; private set; }

    public int ElapsedMinutes { get; private set; }

    public bool Active =>
        !stopped && !session.RestTime.IsZero;

    public static CampRestProcess BeginSpellPreparation(
        CampSession session,
        CampSpellPreparation preparation,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preparation);
        var longest = 0;
        foreach (var member in session.Party.Members)
        {
            var minutes = preparation.CalculateTotalMinutes(member);
            if (longest < minutes)
            {
                longest = minutes;
            }
        }
        session.RestTime.SetHoursAndMinutes(longest);
        return new(session, preparation, random, interactive: true);
    }

    public void CompleteSpellPreparation() =>
        session.RestTime.Clear();

    public void Stop() => stopped = true;

    public IReadOnlyList<CampRestEvent> Step()
    {
        if (!Active)
        {
            throw new InvalidOperationException(
                "The rest has already ended.");
        }

        var events = new List<CampRestEvent>();
        ElapsedMinutes = checked(ElapsedMinutes + 5);
        if (RestStep.Run(
                new RestingParty(this, events), Interactive, preparationTimers, ref baseTick, ref stepsShown))
        {
            stopped = true;
            Interrupted = true;
        }

        return events;
    }

    private sealed class RestingParty(CampRestProcess rest, List<CampRestEvent> events) : IRestingParty
    {
        public int MemberCount => rest.session.Party.Members.Count;

        public int PreparationWait(int member) => rest.session.Party.Members[member].Spells.SpellPreparation;

        public void SetPreparationWait(int member, int wait) =>
            rest.session.Party.Members[member].Spells.SpellPreparation = (short)wait;

        public byte CheckScribeDone(int member, ref bool done) =>
            rest.CheckScribeDone(rest.session.Party.Members[member], ref done, events);

        public byte CheckMemorizeDone(int member, ref bool done) =>
            rest.CheckMemorizeDone(rest.session.Party.Members[member], ref done, events);

        public void CountDownRestTime() => rest.session.RestTime.Decrement(5, RestTime.MinuteComponent);

        public void ShowRestTime() => events.Add(new(CampRestEventKind.RestTimeDisplayed));

        // gametime.pas:535 AdvanceTime(5, 1): the effect handlers that run as effects time out print their messages here, before
        // the heal check, whether or not the rest is interactive (the handlers do not look at it).
        public void AdvanceClock()
        {
            foreach (var message in rest.session.AdvanceRestStep().Messages)
            {
                events.Add(new(CampRestEventKind.CreatureMessage, Message: message));
            }
        }

        public bool CountHealingStep() => rest.session.CountHealingStep();

        public bool HealEveryone() => rest.session.HealEveryone();

        public void AnnounceHealing(bool anyHealed) =>
            events.Add(new(CampRestEventKind.PartyHealed, PartyChanged: anyHealed));

        public int RestPeriod => rest.session.WorldState?.RestPeriod ?? 0;

        public int RestTicks
        {
            get => rest.session.RestTicks;
            set => rest.session.RestTicks = unchecked((ushort)value);
        }

        public int InterruptPercent => rest.session.WorldState!.RestInterruptChance;

        public int RollPercent() => rest.random.Next(1, 100);

        public void AnnounceInterruption() => events.Add(new(CampRestEventKind.Interrupted));
    }

    private byte CheckMemorizeDone(
        Character character,
        ref bool done,
        List<CampRestEvent> events)
    {
        // DECIDED (user, 2026-12-27): DKK's rule for both games. Fix's rest finishes no spell (DKK gametime.pas:340-341,
        // campRestActive), and a disabled character memorizes none (DKK 344). CoK (gametime.pas:364-384) has neither check.
        if (fixRest || !character.InPlay)
        {
            return 0;
        }

        byte level = 0;
        var memorized = character.Spells.Memorized;
        for (var slot = 0;
             slot < memorized.Count && level == 0;
             slot++)
        {
            if (memorized[slot] is not { Pending: true } pending)
            {
                continue;
            }
            if (done)
            {
                level = preparation.SpellLevel(pending.Spell);
                continue;
            }

            character.Spells.SetMemorized(slot, pending.Spell);
            events.Add(new(CampRestEventKind.RestTimeDisplayed));
            events.Add(new(
                CampRestEventKind.SpellCompleted,
                new(
                    character.Identity.Id,
                    pending.Spell,
                    Scribed: false)));
            done = true;
        }
        return level;
    }

    private byte CheckScribeDone(
        Character character,
        ref bool done,
        List<CampRestEvent> events)
    {
        // DECIDED (user, 2026-12-27): DKK's rule for both games. Fix's rest scribes nothing (DKK gametime.pas:374,
        // campRestActive); CoK (gametime.pas:392-426) has no such check.
        if (fixRest)
        {
            return 0;
        }

        byte level = 0;
        foreach (var item in character.Inventory.ToArray())
        {
            if (level != 0)
            {
                break;
            }
            if (!ScrollCastingRules.IsReadable(item))
            {
                continue;
            }

            for (var slot = 0; slot < 3 && level == 0; slot++)
            {
                var entry = ScrollEntry(item, slot);
                if (!entry.Pending || entry.Spell.ChampionsNumber == 0)
                {
                    continue;
                }
                if (done)
                {
                    level = preparation.SpellLevel(entry.Spell);
                    continue;
                }

                character.Spells.SetKnown(entry.Spell, true);
                var result = ItemUseService.CompleteScrollUse(
                    character,
                    item,
                    entry.Spell);
                events.Add(new(CampRestEventKind.RestTimeDisplayed));
                events.Add(new(
                    CampRestEventKind.SpellCompleted,
                    new(
                        character.Identity.Id,
                        entry.Spell,
                        Scribed: true)));
                done = true;
                if (result == ItemUseResult.Removed)
                {
                    // SOURCE DEFECT: the source keeps scanning the
                    // scroll it has just freed; the port moves on to
                    // the next item instead of reading freed memory.
                    break;
                }
            }
        }
        return level;
    }

    private static ScrollSpell ScrollEntry(Item item, int slot)
    {
        var scroll = (ScrollData)item.Variant;
        return slot switch
        {
            0 => scroll.First,
            1 => scroll.Second,
            _ => scroll.Third,
        };
    }
}
