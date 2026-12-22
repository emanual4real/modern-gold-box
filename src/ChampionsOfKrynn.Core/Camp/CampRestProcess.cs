using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampRestProcess
{
    private readonly CampSession session;
    private readonly CampSpellPreparation preparation;
    private readonly IRandom random;
    private readonly byte[] preparationTimers =
        new byte[Party.MaximumMembers];
    private readonly bool memorizeSpells;
    private byte baseTick;
    private byte displayCounter;
    private bool stopped;

    public CampRestProcess(
        CampSession session,
        CampSpellPreparation preparation,
        IRandom random,
        bool interactive,
        bool memorizeSpells = true)
    {
        this.memorizeSpells = memorizeSpells;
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
        session.RestTime.Decrement(5, RestTime.MinuteComponent);
        ElapsedMinutes = checked(ElapsedMinutes + 5);
        displayCounter = unchecked((byte)(displayCounter + 1));
        if (Interactive && displayCounter >= 5)
        {
            events.Add(new(CampRestEventKind.RestTimeDisplayed));
            displayCounter = 0;
        }

        // gametime.pas:535 AdvanceTime(5, 1): the effect handlers that run
        // as effects time out print their messages here, before the heal
        // check, whether or not the rest is interactive (the handlers do
        // not look at it).
        foreach (var message in session.AdvanceRestStep().Messages)
        {
            events.Add(new(
                CampRestEventKind.CreatureMessage,
                Message: message));
        }
        if (session.CheckRestingHeal() is { } healed)
        {
            if (Interactive)
            {
                events.Add(new(CampRestEventKind.RestTimeDisplayed));
            }
            events.Add(new(
                CampRestEventKind.PartyHealed,
                PartyChanged: healed));
        }

        AdvanceSpellPreparation(events);
        AdvanceSpellPreparationBase();
        if (session.CheckRestInterruption(random))
        {
            events.Add(new(CampRestEventKind.RestTimeDisplayed));
            events.Add(new(CampRestEventKind.Interrupted));
            stopped = true;
            Interrupted = true;
        }

        return events;
    }

    private void AdvanceSpellPreparation(List<CampRestEvent> events)
    {
        var members = session.Party.Members;
        for (var index = 0; index < members.Count; index++)
        {
            if (preparationTimers[index] > 0)
            {
                preparationTimers[index]--;
            }
            if (preparationTimers[index] != 0 ||
                members[index].Spells.SpellPreparation != 0)
            {
                continue;
            }

            var done = false;
            var level = CheckScribeDone(members[index], ref done, events);
            if (level == 0)
            {
                level = CheckMemorizeDone(
                    members[index],
                    ref done,
                    events);
            }
            preparationTimers[index] = unchecked((byte)(level * 3));
        }
    }

    private void AdvanceSpellPreparationBase()
    {
        baseTick = unchecked((byte)(baseTick + 1));
        if (baseTick < 12)
        {
            return;
        }

        baseTick = 0;
        var members = session.Party.Members;
        for (var index = 0; index < members.Count; index++)
        {
            var spells = members[index].Spells;
            if (spells.SpellPreparation <= 0)
            {
                continue;
            }
            spells.SpellPreparation--;
            if (spells.SpellPreparation != 0)
            {
                continue;
            }

            var done = true;
            var level = CheckScribeDone(members[index], ref done, null);
            if (level == 0)
            {
                level = CheckMemorizeDone(
                    members[index],
                    ref done,
                    null);
            }
            preparationTimers[index] = unchecked((byte)(level * 3));
        }
    }

    private byte CheckMemorizeDone(
        Character character,
        ref bool done,
        List<CampRestEvent>? events)
    {
        // PORT DEFECT: user override (CoK). Fix's rest does not memorize, as
        // in DKK (camp.pas:1265-1280, campRestActive); otherwise queued
        // spells would return without the preparation wait. CoK has no
        // such check (gametime.pas:364-384).
        if (!memorizeSpells)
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
            events!.Add(new(CampRestEventKind.RestTimeDisplayed));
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
        List<CampRestEvent>? events)
    {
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
                events!.Add(new(CampRestEventKind.RestTimeDisplayed));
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
