using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>What a stepped test rest did, summed over its five-minute steps.</summary>
internal sealed record RestRun(
    List<AgedEffect> ExpiredEffects,
    List<CreatureMessage> Messages)
{
    /// <summary>The 288th-step heals (gametime.pas:343), whether or not a member changed.</summary>
    public int HealingTicks { get; set; }
}

internal static class CampSessionRestExtensions
{
    /// <summary>
    /// Rests as the source does: BeginRest once (gametime.pas:505), then one
    /// AdvanceTime(5, 1) and CheckRestingHeal per five minutes
    /// (gametime.pas:529-537). A trailing span under five minutes is not run.
    /// </summary>
    public static RestRun RestFor(this CampSession session, int minutes)
    {
        var run = new RestRun([], []);
        session.BeginRest();
        for (var step = 0; step < minutes / 5; step++)
        {
            var advance = session.AdvanceRestStep();
            run.ExpiredEffects.AddRange(advance.ExpiredEffects);
            run.Messages.AddRange(advance.Messages);
            if (session.CountHealingStep())
            {
                session.HealEveryone();
                run.HealingTicks++;
            }
        }

        return run;
    }
}
