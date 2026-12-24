using Krynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// CoK's Fix: <see cref="CampFixRules"/> over the party. The screen rests between the stages (<see cref="Begin"/>, then
/// <see cref="FinishHealingRest"/>, then <see cref="FinishCureRest"/>) and shows the messages the cures made; <see cref="Execute"/> runs them all
/// through a rest service, as the headless tests do.
/// </summary>
public sealed class CampFixPlan
{
    private readonly CampFixRules rules;
    private readonly Host host;

    public CampFixPlan(Party party, IRandom random, Func<Action>? saveRestTime = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(random);
        host = new Host(new DiceRoller(random), saveRestTime ?? (() => () => { }));
        rules = new CampFixRules([.. party.Members.Select(member => new CampFixMember(member))], host);
    }

    public CampFixRules Rules => rules;

    /// <summary>The minutes the next rest takes, as the last stage set them.</summary>
    public int RestMinutes => host.Minutes;

    /// <summary>The messages the cures made, in order: who and what (Magic.PrintCreatureMessage).</summary>
    public IReadOnlyList<(Character Who, string Text)> Messages => host.Messages;

    /// <summary>Takes the messages shown so far.</summary>
    public void ClearMessages() => host.Messages.Clear();

    /// <summary>The healing rest's time is set; false when Fix has nothing to do (anti-magic area, nothing missing, no cure needed).</summary>
    public bool Begin(bool antiMagic) => rules.Begin(antiMagic);

    public void FinishHealingRest() => rules.FinishHealingRest();

    public void FinishCureRest() => rules.FinishCureRest();

    /// <summary>The whole Fix, resting through <paramref name="rest"/>; true when a rest was interrupted.</summary>
    public bool Execute(bool antiMagic, ICampRestService rest)
    {
        ArgumentNullException.ThrowIfNull(rest);
        if (!Begin(antiMagic))
        {
            return false;
        }

        if (rest.Rest(RestMinutes).Interrupted)
        {
            return true;
        }

        FinishHealingRest();
        if (rest.Rest(RestMinutes).Interrupted)
        {
            return true;
        }

        FinishCureRest();
        return false;
    }

    private sealed class Host(DiceRoller dice, Func<Action> saveRestTime) : IFixHost
    {
        public int Minutes { get; private set; }

        public List<(Character Who, string Text)> Messages { get; } = [];

        public int Roll(int count, int sides) => dice.Roll(checked((byte)count), checked((byte)sides));

        public void SetRestTime(int minutes) => Minutes = minutes;

        public Action SaveRestTime() => saveRestTime();

        public bool Rest() => throw new InvalidOperationException("The screen or Execute rests between the stages.");

        public void Announce(IFixMember member, string text) => Messages.Add((((CampFixMember)member).Character, text));

        public void Redraw()
        {
        }
    }
}
