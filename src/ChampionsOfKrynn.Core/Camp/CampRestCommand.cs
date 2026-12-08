using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampRestCommand
{
    private sealed class RestSpellState(
        int baseMinutes,
        int elapsedMinutes)
    {
        public int RemainingBaseMinutes { get; set; } = baseMinutes;
        public int TimerMinutes { get; set; }
        public int ElapsedMinutes { get; set; } = elapsedMinutes;
        public bool Started { get; set; }
    }

    private readonly CampSpellPreparation preparation;
    private readonly ICampRestService rest;
    private readonly Dictionary<CharacterId, RestSpellState> spellStates = [];

    public CampRestCommand(CampSpellPreparation preparation, ICampRestService rest)
    {
        this.preparation = preparation ?? throw new ArgumentNullException(nameof(preparation));
        this.rest = rest ?? throw new ArgumentNullException(nameof(rest));
    }

    public CampRestResult Execute(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var minutes = CalculateMinutes(party);
        var outcome = rest.Rest(minutes);
        return Execute(party, outcome);
    }

    public int CalculateMinutes(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var minutes = 0;
        foreach (var member in party.Members)
        {
            var state = spellStates.GetValueOrDefault(
                member.Identity.Id);
            var remaining = state is null
                ? preparation.CalculateMinutes(member)
                : state.RemainingBaseMinutes +
                  PendingPreparationMinutes(member);
            minutes = Math.Max(minutes, remaining);
        }

        return minutes;
    }

    private int PendingPreparationMinutes(Character character)
    {
        var minutes = 0;
        foreach (var item in character.Inventory)
        {
            if (item.Variant is not ScrollData scroll)
            {
                continue;
            }
            minutes += PendingLevelMinutes(scroll.First);
            minutes += PendingLevelMinutes(scroll.Second);
            minutes += PendingLevelMinutes(scroll.Third);
        }
        foreach (var memorized in character.Spells.Memorized)
        {
            if (memorized is { Pending: true })
            {
                minutes += SpellLevel(memorized.Spell) * 15;
            }
        }
        return minutes;
    }

    private int PendingLevelMinutes(ScrollSpell spell) =>
        spell.Pending
            ? SpellLevel(spell.Spell) * 15
            : 0;

    public CampRestResult Execute(
        Party party,
        CampRestOutcome outcome,
        int? plannedMinutes = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(outcome);
        var minutes = plannedMinutes ?? CalculateMinutes(party);
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        ArgumentOutOfRangeException.ThrowIfNegative(
            outcome.ElapsedMinutes);
        if (outcome.ElapsedMinutes > minutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(outcome),
                $"Elapsed rest time cannot exceed {minutes} minutes.");
        }
        if (!outcome.Interrupted &&
            outcome.ElapsedMinutes != minutes)
        {
            throw new ArgumentException(
                "An uninterrupted rest must complete the planned time.",
                nameof(outcome));
        }

        var completions = new List<CampSpellCompletion>();
        foreach (var member in party.Members)
        {
            completions.AddRange(preparation.Advance(member, outcome.ElapsedMinutes));
        }

        return new(minutes, outcome.Interrupted, outcome.ElapsedMinutes, completions);
    }

    public IReadOnlyList<CampSpellCompletion> AdvanceStep(
        Party party,
        int elapsedMinutes)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedMinutes);
        var completions = new List<CampSpellCompletion>();
        foreach (var member in party.Members)
        {
            var state = spellStates.GetValueOrDefault(
                member.Identity.Id);
            if (state is null)
            {
                state = CreateState(member);
                spellStates[member.Identity.Id] = state;
            }
            if (state.RemainingBaseMinutes > 0)
            {
                var baseStep = Math.Min(
                    elapsedMinutes,
                    state.RemainingBaseMinutes);
                state.RemainingBaseMinutes -= baseStep;
                state.ElapsedMinutes += baseStep;
                member.Spells.SetPreparationElapsedMinutes(
                    state.ElapsedMinutes);
                elapsedMinutes -= baseStep;
                if (state.RemainingBaseMinutes > 0 ||
                    elapsedMinutes == 0)
                {
                    continue;
                }
            }
            AdvanceCharacterTimer(
                member,
                state,
                elapsedMinutes,
                completions);
        }
        return completions;
    }

    public void Initialize(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        spellStates.Clear();
        foreach (var member in party.Members)
        {
            spellStates[member.Identity.Id] =
                CreateState(member);
        }
    }

    private RestSpellState CreateState(Character character)
    {
        preparation.CalculateMinutes(character);
        var baseMinutes =
            character.Spells.SpellPreparation * 60;
        var elapsed =
            character.Spells.SpellPreparationElapsedMinutes;
        return new(
            Math.Max(0, baseMinutes - elapsed),
            elapsed);
    }

    private void AdvanceCharacterTimer(
        Character character,
        RestSpellState state,
        int elapsedMinutes,
        List<CampSpellCompletion> completions)
    {
        if (!state.Started)
        {
            var next = NextPendingLevel(character);
            if (next == 0)
            {
                return;
            }
            state.TimerMinutes = next * 15;
            state.Started = true;
        }
        while (elapsedMinutes > 0 &&
               state.Started)
        {
            var step = Math.Min(
                elapsedMinutes,
                state.TimerMinutes);
            state.TimerMinutes -= step;
            state.ElapsedMinutes += step;
            elapsedMinutes -= step;
            character.Spells.SetPreparationElapsedMinutes(
                state.ElapsedMinutes);
            if (state.TimerMinutes > 0)
            {
                break;
            }
            var completion =
                CampSpellActivities.CompleteNext(character);
            if (completion is not null)
            {
                completions.Add(completion);
            }
            var next = NextPendingLevel(character);
            if (next == 0)
            {
                state.Started = false;
                character.Spells.SpellPreparation = 0;
                character.Spells.SpellPreparationElapsedMinutes =
                    0;
                break;
            }
            state.TimerMinutes = next * 15;
        }
    }

    private byte NextPendingLevel(Character character)
    {
        foreach (var item in character.Inventory)
        {
            if (item.Variant is not ScrollData scroll)
            {
                continue;
            }
            foreach (var spell in new[]
                     {
                         scroll.First,
                         scroll.Second,
                         scroll.Third,
                     })
            {
                if (spell.Pending)
                {
                    return SpellLevel(spell.Spell);
                }
            }
        }
        foreach (var memorized in character.Spells.Memorized)
        {
            if (memorized is { Pending: true })
            {
                return SpellLevel(memorized.Spell);
            }
        }
        return 0;
    }

    private byte SpellLevel(SpellId spell) =>
        KnownSpellDefinitions.All
            .Single(definition => definition.Id == spell)
            .Level;
}
