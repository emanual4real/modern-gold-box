using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace PoolOfRadiance.Core.Characters;

/// <summary>What time and a day's rest do to a Pool of Radiance party (OVL20.PAS).</summary>
public static class PoolRest
{
    /// <summary>OVL20.PAS:871, RestHealCheckInterval: the five-minute steps in a day.</summary>
    public const int HealingSteps = 288;

    // The effect that keeps a member from being healed by rest (OVL24.PAS:175D, HealCharacter with flag 0).
    private const byte NoRestHealing = (byte)EffectKind.MummyDiseaseNoHealing;

    /// <summary>OVL20.PAS:CheckRestHealing: a hit point back for each member; true when any took it.</summary>
    public static bool HealEveryone(IEnumerable<PoolCharacter> party)
    {
        var healed = false;
        foreach (var member in party)
        {
            if (member.Effects.All(effect => effect.Id != NoRestHealing))
            {
                healed |= PoolDamageRules.Heal(member, 1);
            }
        }
        return healed;
    }

    // OVL20.PAS:98, MaxAffectStep.
    private const int MaximumStep = 10;

    /// <summary>
    /// OVL20.PAS:AdvanceAffectDurations: the lay-on-hands wait and the timed effects lose the minutes, the effects on the
    /// shared <see cref="EffectAging"/>.
    /// </summary>
    public static void PassMinutes(IEnumerable<PoolCharacter> party, int minutes)
    {
        foreach (var member in party)
        {
            Age(member, minutes, node => member.Effects.Remove(node));
        }
    }

    /// <summary>One character's minutes; <paramref name="expire"/> takes off an effect that has run out.</summary>
    // SOURCE DEFECT: OVL20.PAS:98-200, as in the Krynn games: when an effect after the first runs out, the walk resumes
    // at the first, which loses the step again. Kept (<see cref="EffectAging.Age{TNode}"/>).
    public static void Age(PoolCharacter member, int minutes, Action<Effect> expire)
    {
        ArgumentNullException.ThrowIfNull(member);
        member.LayOnHandsWait = (ushort)Math.Max(0, member.LayOnHandsWait - minutes);
        member.CureWaits = [.. member.CureWaits.Where(wait => wait > minutes).Select(wait => (ushort)(wait - minutes))];
        var effects = new Aging(member, expire);
        for (var left = minutes; left > 0; left -= MaximumStep)
        {
            EffectAging.Age(effects, (byte)Math.Min(left, MaximumStep));
        }
    }

    // The list is read anew each time: removing an effect may put another list in its place.
    private sealed class Aging(PoolCharacter member, Action<Effect> expire) : IAgingEffects<Effect>
    {
        public IReadOnlyList<Effect> Nodes => member.Effects;

        public int Duration(Effect node) => node.Duration;

        public Effect Shorten(Effect node, byte step)
        {
            node.Duration -= step;
            return node;
        }

        public void Expire(Effect node) => expire(node);
    }
}

/// <summary>
/// The party while it rests in camp, one five-minute step at a time (OVL20.PAS:RunRestPeriod), on the shared
/// <see cref="RestStep"/>.
/// </summary>
/// <param name="interruption">
/// The area script's words for a random interruption: the five-minute steps between rolls (0 for never) and the percent
/// chance (OVL20.PAS:636-655).
/// </param>
/// <param name="pass">Passes the minutes, ending effects as <see cref="Magic.PoolCampMagic.PassMinutes"/> does; with none
/// an effect that runs out is only taken off.</param>
public sealed class PoolRestingParty(
    IReadOnlyList<PoolCharacter> party, RestTime time, Func<GameClock> clock,
    Func<(int Period, int Percent)>? interruption = null, IRandom? random = null, Action<int>? pass = null) : IRestingParty
{
    private int healingSteps;

    /// <summary>The rest is Fix's, which finishes no spell.</summary>
    public bool FixRest { get; set; }

    /// <summary>What the step in hand has to show.</summary>
    public List<RestNotice> Notices { get; } = [];

    /// <summary>OVL15.PAS:MakeCamp: the day starts again when the party makes camp.</summary>
    public void Camp() => healingSteps = 0;

    public void CountDownRestTime() => time.Decrement(5, RestTimeRules.Minutes);

    public void ShowRestTime() => Notices.Add(new RestNotice.Time());

    public void AdvanceClock()
    {
        clock().Advance(GameClockUnit.Minute, 5);
        if (pass is null)
        {
            PoolRest.PassMinutes(party, 5);
        }
        else
        {
            pass(5);
        }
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

    public int RestPeriod => interruption?.Invoke().Period ?? 0;

    public int RestTicks { get; set; }

    public int InterruptPercent => interruption?.Invoke().Percent ?? 0;

    public int RollPercent() => random?.Next(1, 100) ?? 100;

    public void AnnounceInterruption() => Notices.Add(new RestNotice.Interrupted());

    public int MemberCount => party.Count;

    public int PreparationWait(int member) => party[member].RestHours;

    public void SetPreparationWait(int member, int wait) => party[member].RestHours = (byte)wait;

    public byte CheckScribeDone(int member, ref bool done) =>
        SpellFinishing.Scribe(new PoolPreparingCaster(party[member], Notices), FixRest, ref done);

    // DECIDED (user, 2026-12-30): a member who is down memorizes nothing, as in DKK (gametime.pas:344). OVL20.PAS:447-469
    // has no such check, but there a downed member has no spell waiting: a cast empties the slot and the camp drops the
    // rest (OVL15.PAS:172), both of which D1 changed here.
    public byte CheckMemorizeDone(int member, ref bool done) =>
        SpellFinishing.Memorize(new PoolPreparingCaster(party[member], Notices), FixRest,
            enabled: party[member].Status == CreatureStatus.Okay, ref done);
}
