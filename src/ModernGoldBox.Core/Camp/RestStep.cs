using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Camp;

/// <summary>What one step of resting asks of the game: its clock, healing, spell preparation and wandering encounters.</summary>
public interface IRestingParty : ISpellPreparationParty
{
    /// <summary>Takes five minutes off the rest time.</summary>
    void CountDownRestTime();

    void ShowRestTime();

    /// <summary>Moves the game clock on five minutes, timing out effects.</summary>
    void AdvanceClock();

    /// <summary>Counts a step toward the day's healing; true once a day has passed, which starts the count again.</summary>
    bool CountHealingStep();

    /// <summary>Gives each member a hit point back; true when any member took it.</summary>
    bool HealEveryone();

    void AnnounceHealing(bool anyHealed);

    /// <summary>The steps between the rolls for an interruption; 0 where rest is never interrupted.</summary>
    int RestPeriod { get; }

    int RestTicks { get; set; }

    int InterruptPercent { get; }

    int RollPercent();

    void AnnounceInterruption();
}

/// <summary>
/// One pass of gametime.pas CampRest's loop (CoK and DKK): five minutes of rest, with the day's healing (CheckRestingHeal),
/// spell memorizing and scribing, and the roll for an interruption.
/// </summary>
public static class RestStep
{
    /// <param name="interactive">True when the party rests from the camp menu, which shows the time passing.</param>
    /// <param name="preparationTimers">Each member's spell preparation timer, in party order.</param>
    /// <param name="baseTick">The count between preparation waits, kept across a rest.</param>
    /// <param name="stepsShown">The steps since the rest time was last shown, kept across a rest.</param>
    /// <returns>True when a wandering encounter interrupted the rest.</returns>
    public static bool Run(
        IRestingParty party, bool interactive, Span<byte> preparationTimers, ref byte baseTick, ref int stepsShown)
    {
        ArgumentNullException.ThrowIfNull(party);
        party.CountDownRestTime();
        stepsShown++;
        if (interactive && stepsShown >= 5)
        {
            party.ShowRestTime();
            stepsShown = 0;
        }

        party.AdvanceClock();
        if (party.CountHealingStep())
        {
            var healed = party.HealEveryone();
            if (interactive)
            {
                party.ShowRestTime();
            }

            party.AnnounceHealing(healed);
        }

        SpellPreparationTimers.Advance(party, preparationTimers);
        SpellPreparationTimers.AdvanceWaits(party, preparationTimers, ref baseTick);
        if (party.RestPeriod <= 0)
        {
            return false;
        }

        party.RestTicks++;
        if (party.RestTicks < party.RestPeriod)
        {
            return false;
        }

        party.RestTicks = 0;
        if (party.RollPercent() > party.InterruptPercent)
        {
            return false;
        }

        party.ShowRestTime();
        party.AnnounceInterruption();
        return true;
    }
}

/// <summary>
/// What gametime.pas CampRest (CoK 484-557, DKK 460-534) keeps between the steps of one rest: the party's spell preparation
/// timers, the count between preparation waits and the steps since the rest time was shown.
/// </summary>
public sealed class RestProgress
{
    private readonly byte[] preparationTimers = new byte[32];
    private byte baseTick;
    private int stepsShown;

    /// <summary>Starts a rest again from nothing.</summary>
    public void Begin()
    {
        Array.Clear(preparationTimers);
        baseTick = 0;
        stepsShown = 0;
    }

    /// <summary><see cref="RestStep.Run"/> for this rest.</summary>
    /// <returns>True when a wandering encounter interrupted the rest.</returns>
    public bool Step(IRestingParty party, bool interactive) =>
        RestStep.Run(party, interactive, preparationTimers, ref baseTick, ref stepsShown);
}
