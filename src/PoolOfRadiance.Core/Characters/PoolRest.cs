using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;

namespace PoolOfRadiance.Core.Characters;

/// <summary>What time and a day's rest do to a Pool of Radiance party (OVL20.PAS).</summary>
public static class PoolRest
{
    /// <summary>OVL20.PAS:871, RestHealCheckInterval: the five-minute steps in a day.</summary>
    public const int HealingSteps = 288;

    // The effect that keeps a member from being healed by rest (OVL24.PAS:175D, HealCharacter with flag 0).
    private const byte NoRestHealing = 0x32;

    /// <summary>OVL20.PAS:CheckRestHealing: a hit point back for each member; true when any took it.</summary>
    public static bool HealEveryone(IEnumerable<PoolCharacter> party)
    {
        var healed = false;
        foreach (var member in party)
        {
            if (member.CurrentHitPoints < member.MaximumHitPoints && member.Effects.All(effect => effect.Id != NoRestHealing))
            {
                member.CurrentHitPoints++;
                healed = true;
            }
        }
        return healed;
    }

    /// <summary>
    /// OVL20.PAS:AdvanceAffectDurations: timed effects and the lay-on-hands wait lose the minutes; one that does not
    /// outlast them ends. A duration of 0 is permanent.
    /// </summary>
    // Unimplemented: what an effect's end does (RemoveAffect runs its handler), with the effects (phase 5).
    public static void PassMinutes(IEnumerable<PoolCharacter> party, int minutes)
    {
        foreach (var member in party)
        {
            member.LayOnHandsWait = (ushort)Math.Max(0, member.LayOnHandsWait - minutes);
            for (var index = member.Effects.Count - 1; index >= 0; index--)
            {
                var effect = member.Effects[index];
                if (effect.Duration == 0)
                {
                    continue;
                }
                if (minutes < effect.Duration)
                {
                    effect.Duration = (ushort)(effect.Duration - minutes);
                }
                else
                {
                    member.Effects.RemoveAt(index);
                }
            }
        }
    }
}

/// <summary>
/// The party while it rests in camp, one five-minute step at a time (OVL20.PAS:RunRestPeriod), on the shared
/// <see cref="RestStep"/>.
/// </summary>
// Unimplemented: memorizing and scribing while resting (with PoR's spell memory), and the random interruption, whose
// period and chance the area's script sets (phase 3).
public sealed class PoolRestingParty(IReadOnlyList<PoolCharacter> party, RestTime time, Func<GameClock> clock) : IRestingParty
{
    private int healingSteps;

    /// <summary>What the step in hand has to show.</summary>
    public List<RestNotice> Notices { get; } = [];

    /// <summary>OVL15.PAS:MakeCamp: the day starts again when the party makes camp.</summary>
    public void Camp() => healingSteps = 0;

    public void CountDownRestTime() => time.Decrement(5, RestTimeRules.Minutes);

    public void ShowRestTime() => Notices.Add(new RestNotice.Time());

    public void AdvanceClock()
    {
        clock().Advance(GameClockUnit.Minute, 5);
        PoolRest.PassMinutes(party, 5);
    }

    public bool CountHealingStep()
    {
        if (++healingSteps < PoolRest.HealingSteps)
        {
            return false;
        }
        healingSteps = 0;
        return true;
    }

    public bool HealEveryone() => PoolRest.HealEveryone(party);

    public void AnnounceHealing(bool anyHealed) => Notices.Add(new RestNotice.PartyHealed(anyHealed));

    public int RestPeriod => 0;

    public int RestTicks { get; set; }

    public int InterruptPercent => 0;

    public int RollPercent() => 100;

    public void AnnounceInterruption() => Notices.Add(new RestNotice.Interrupted());

    public int MemberCount => 0;

    public int PreparationWait(int member) => 0;

    public void SetPreparationWait(int member, int wait)
    {
    }

    public byte CheckScribeDone(int member, ref bool done) => 0;

    public byte CheckMemorizeDone(int member, ref bool done) => 0;
}
