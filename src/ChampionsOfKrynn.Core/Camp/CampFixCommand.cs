using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampFixCommand
{
    private readonly IRandom random;
    private readonly ICampRestService rest;

    public CampFixCommand(IRandom random, ICampRestService rest)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.rest = rest ?? throw new ArgumentNullException(nameof(rest));
    }

    public CampFixResult Execute(Party party)
    {
        var prepared = Prepare(party);
        if (prepared.MissingHitPoints == 0)
        {
            return prepared;
        }

        var restOutcome = rest.Rest(prepared.RestMinutes);
        return Complete(party, prepared, restOutcome);
    }

    public CampFixResult Prepare(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var missing = MissingHitPoints(party);
        if (missing == 0)
        {
            return new(0, 0, 0, 0, false);
        }

        return new(
            missing,
            RollMemorizedCures(party),
            0,
            ComputeFixRestTime(party, missing),
            false);
    }

    public CampFixResult Complete(
        Party party,
        CampFixResult prepared,
        CampRestOutcome restOutcome)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentNullException.ThrowIfNull(restOutcome);
        if (restOutcome.Interrupted)
        {
            return new(
                prepared.MissingHitPoints,
                prepared.HealingRolled,
                0,
                prepared.RestMinutes,
                true,
                restOutcome.ElapsedMinutes);
        }

        var healing = prepared.HealingRolled +
            RollCureSlots(
                party,
                out var lightSlots,
                out var seriousSlots,
                out var criticalSlots);
        _ = (lightSlots, seriousSlots, criticalSlots);
        return ApplyHealing(
            party,
            prepared.MissingHitPoints,
            healing,
            prepared.RestMinutes,
            false,
            restOutcome.ElapsedMinutes);
    }

    private int ComputeFixRestTime(Party party, int missing)
    {
        var required = 0;
        // SOURCE DEFECT: camp.pas:1034-1077 never initializes healingMinutes; C# requires a defined start, so 0 is used.
        var healingEstimate = 0;
        // DECIDED (user, 2026-12-23, Fix; CA-D8): camp.pas:1046-1077 declares the light, serious and critical minutes outside the member loop and only
        // reassigns them for a member who can cast, so a member who cannot cast repeats the previous member's values and adds the score again. The
        // minutes start at 0 for each member here, so only real casters count.
        foreach (var member in party.Members)
        {
            var lightMinutes = 0;
            var seriousMinutes = 0;
            var criticalMinutes = 0;
            var characterMinutes = 0;
            if (CanCast(member))
            {
                lightMinutes = member.SpellSlots.Get(0, 1) * 15;
                seriousMinutes = member.SpellSlots.Get(0, 4) * 60;
                criticalMinutes = member.SpellSlots.Get(0, 5) * 75;
            }

            if (lightMinutes > 0)
            {
                characterMinutes = 240;
                healingEstimate += 27;
            }

            if (seriousMinutes + criticalMinutes > 0)
            {
                characterMinutes = 360;
                healingEstimate += criticalMinutes > 0 ? 78 : 34;
            }

            characterMinutes += lightMinutes + seriousMinutes + criticalMinutes;
            required = Math.Max(required, characterMinutes);
        }

        if (missing < healingEstimate)
        {
            var reductionRatio = healingEstimate / missing;
            if (reductionRatio > 0)
            {
                required /= reductionRatio;
            }
        }

        return required;
    }

    private int RollMemorizedCures(Party party)
    {
        var healing = 0;
        foreach (var member in party.Members.Where(CanCast))
        {
            // camp.pas:995-999 matches the plain spell ID, so a spell
            // still waiting to be memorized does not heal.
            foreach (var memorized in member.Spells.Memorized
                         .Where(slot => slot is { Pending: false }))
            {
                healing += memorized?.Spell.ChampionsNumber switch
                {
                    3 => Roll(1, 8),
                    58 => Roll(2, 8) + 1,
                    71 => Roll(3, 8) + 3,
                    _ => 0,
                };
            }
        }

        return healing;
    }

    private int RollCureSlots(Party party, out int light, out int serious, out int critical)
    {
        light = 0;
        serious = 0;
        critical = 0;
        foreach (var member in party.Members.Where(CanCast))
        {
            light += member.SpellSlots.Get(0, 1);
            serious += member.SpellSlots.Get(0, 4);
            critical += member.SpellSlots.Get(0, 5);
        }

        var healing = 0;
        healing += Enumerable.Range(0, light).Sum(_ => Roll(1, 8));
        healing += Enumerable.Range(0, serious).Sum(_ => Roll(2, 8) + 1);
        healing += Enumerable.Range(0, critical).Sum(_ => Roll(3, 8) + 3);
        return healing;
    }

    private CampFixResult ApplyHealing(
        Party party,
        int missing,
        int healing,
        int restMinutes,
        bool interrupted,
        int elapsedMinutes)
    {
        var applied = 0;
        foreach (var member in party.Members)
        {
            var needed = member.MaximumHitPoints - member.CurrentHitPoints;
            var amount = Math.Min(Math.Max(needed, 0), Math.Max(healing, 0));
            member.CurrentHitPoints = checked((byte)(member.CurrentHitPoints + amount));
            applied += amount;
            healing -= amount;
        }

        return new(
            missing,
            applied + healing,
            applied,
            restMinutes,
            interrupted,
            elapsedMinutes);
    }

    private int Roll(int count, int sides)
    {
        var total = 0;
        for (var roll = 0; roll < count; roll++)
        {
            total += random.Next(1, sides);
        }

        return total;
    }

    private static bool CanCast(Character character) =>
        character.Status == CreatureStatus.Okay;

    private static int MissingHitPoints(Party party) =>
        party.Members.Sum(character => Math.Max(0, character.MaximumHitPoints - character.CurrentHitPoints));
}
