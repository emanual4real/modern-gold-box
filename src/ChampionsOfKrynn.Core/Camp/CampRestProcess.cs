using Krynn.Core.Time;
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
    private readonly RestProgress progress = new();
    private readonly bool fixRest;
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

    /// <summary>One five-minute step; returns what it showed, in order.</summary>
    public IReadOnlyList<RestNotice> Step()
    {
        if (!Active)
        {
            throw new InvalidOperationException(
                "The rest has already ended.");
        }

        var events = new List<RestNotice>();
        ElapsedMinutes = checked(ElapsedMinutes + 5);
        if (progress.Step(new RestingParty(this, events), Interactive))
        {
            stopped = true;
            Interrupted = true;
        }

        return events;
    }

    private sealed class RestingParty(CampRestProcess rest, List<RestNotice> events) : IRestingParty
    {
        public int MemberCount => rest.session.Party.Members.Count;

        public int PreparationWait(int member) => rest.session.Party.Members[member].Spells.SpellPreparation;

        public void SetPreparationWait(int member, int wait) =>
            rest.session.Party.Members[member].Spells.SpellPreparation = (short)wait;

        public byte CheckScribeDone(int member, ref bool done) =>
            rest.CheckScribeDone(rest.session.Party.Members[member], ref done, events);

        public byte CheckMemorizeDone(int member, ref bool done) =>
            rest.CheckMemorizeDone(rest.session.Party.Members[member], ref done, events);

        public void CountDownRestTime() => rest.session.RestTime.Decrement(5, RestTimeRules.Minutes);

        public void ShowRestTime() => events.Add(new RestNotice.Time());

        // gametime.pas:535 AdvanceTime(5, 1): the effect handlers that run as effects time out print their messages here, before
        // the heal check, whether or not the rest is interactive (the handlers do not look at it).
        public void AdvanceClock()
        {
            foreach (var message in rest.session.AdvanceRestStep().Messages)
            {
                events.Add(rest.Notice(message));
            }
        }

        public bool CountHealingStep() => rest.session.CountHealingStep();

        public bool HealEveryone() => rest.session.HealEveryone();

        public void AnnounceHealing(bool anyHealed) =>
            events.Add(new RestNotice.PartyHealed(anyHealed));

        public int RestPeriod => rest.session.WorldState?.RestPeriod ?? 0;

        public int RestTicks
        {
            get => rest.session.RestTicks;
            set => rest.session.RestTicks = unchecked((ushort)value);
        }

        public int InterruptPercent => rest.session.WorldState!.RestInterruptChance;

        public int RollPercent() => rest.random.Next(1, 100);

        public void AnnounceInterruption() => events.Add(new RestNotice.Interrupted());
    }

    // An effect handler's PrintCreatureMessage (charhlp.pas:973-994) as an effect times out during the rest.
    private RestNotice Notice(CreatureMessage message) => message.Kind switch
    {
        CreatureMessageKind.BottomLine => new RestNotice.BottomLine(message.Text),
        CreatureMessageKind.Sound => new RestNotice.Sound(message.Sound),
        _ => new RestNotice.Creature(
            session.Party.Members.FirstOrDefault(member => member.Identity.Id == message.Character) is { } found
                ? new PartyMemberView(found)
                : null,
            message.Text,
            true),
    };

    private byte CheckMemorizeDone(
        Character character,
        ref bool done,
        List<RestNotice> events) =>
        SpellFinishing.Memorize(new Caster(this, character, events), fixRest, character.InPlay, ref done);

    private byte CheckScribeDone(
        Character character,
        ref bool done,
        List<RestNotice> events) =>
        SpellFinishing.Scribe(new Caster(this, character, events), fixRest, ref done);

    private sealed class Caster(CampRestProcess rest, Character character, List<RestNotice> events)
        : IPreparingCaster<SpellId, Item>
    {
        public IReadOnlyList<(int Slot, SpellId Spell)> PendingMemorized() =>
            [.. character.Spells.Memorized
                .Select((memorized, slot) => (memorized, slot))
                .Where(entry => entry.memorized is { Pending: true })
                .Select(entry => (entry.slot, entry.memorized!.Spell))];

        public void Memorize(int slot)
        {
            var spell = character.Spells.Memorized[slot]!.Spell;
            character.Spells.SetMemorized(slot, spell);
            Announce(spell, scribed: false);
        }

        public IReadOnlyList<Item> ReadableScrolls() =>
            [.. character.Inventory.Where(ScrollCastingRules.IsReadable)];

        public bool TryGetScribing(Item scroll, int entry, out SpellId spell)
        {
            var data = (ScrollData)scroll.Variant;
            var held = entry switch
            {
                0 => data.First,
                1 => data.Second,
                _ => data.Third,
            };
            spell = held.Spell;
            return held.Pending && held.Spell.ChampionsNumber != 0;
        }

        public Item? Scribe(Item scroll, SpellId spell)
        {
            character.Spells.SetKnown(spell, true);
            var result = ItemUseService.CompleteScrollUse(character, scroll, spell);
            Announce(spell, scribed: true);
            return result == ItemUseResult.Removed ? null : scroll;
        }

        public byte Level(SpellId spell) => rest.preparation.SpellLevel(spell);

        private void Announce(SpellId spell, bool scribed)
        {
            events.Add(new RestNotice.Time());
            events.Add(new RestNotice.SpellPrepared(
                new PartyMemberView(character), scribed, KnownSpellDefinitions.All[spell.ChampionsNumber - 1].Name));
        }
    }
}
