using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// A CoK fight in progress (combat.pas:CombatMain) on the shared loop: the screen plays it a step at a time with <see cref="Step"/> and
/// shows what happened. The fight's parts are wired here.
/// </summary>
public sealed class ChampionsFightSession : ICombatScene<CombatantState>, IDisposable
{
    private readonly PausableSteps steps;

    public ChampionsFightSession(
        ChampionsFight fight, ChampionsAiSettings settings, GameClock? clock = null, byte surpriseMask = 0, bool demoMode = false)
    {
        ArgumentNullException.ThrowIfNull(fight);
        Fight = fight;
        var caster = new ChampionsSpellCaster(fight);
        caster.Flew = bolt => fight.Fly(new SpellBoltFlight(bolt, caster.InDungeon));
        caster.Stretched = (from, to) => fight.Fly(new LightningStretch(from, to));
        Ai = new ChampionsAiServices(fight, new ChampionsCombatSpellActions(fight, caster), settings);
        Services = new ChampionsFightServices(fight, Ai, clock);
        Loop = Services.CreateLoop(surpriseMask, demoMode);
        Actions = new ChampionsManualActions(fight, Ai, caster, Loop);
        steps = new(Loop.Steps());
    }

    public ChampionsFight Fight { get; }

    public ChampionsAiServices Ai { get; }

    /// <summary>The loop's hooks, where the screen puts the player's turn and its questions.</summary>
    public ChampionsFightServices Services { get; }

    public CombatLoop<CombatantState> Loop { get; }

    /// <summary>The player's menu actions.</summary>
    public ChampionsManualActions Actions { get; }

    public IReadOnlyList<CombatantState> Creatures => Fight.Creatures;

    public CombatMap<CombatantState> Map => Fight.Map;

    public CombatArenaGrid Arena => Fight.State.Arena;

    /// <summary>The fight has ended.</summary>
    public bool Finished { get; private set; }

    /// <summary>
    /// Makes <see cref="Step"/> also stop at each thing a screen shows, as the source draws it and goes on; <see cref="Showing"/> is
    /// true at such a stop. Set before the first <see cref="Step"/>.
    /// </summary>
    public bool ShowAsItHappens
    {
        set => Fight.Present = value ? steps.Pause : null;
    }

    /// <summary>True when the last <see cref="Step"/> stopped in the middle of a turn to have something shown.</summary>
    public bool Showing => steps.Paused;

    /// <summary>
    /// Plays to the next stop: the end of a creature's turn, a wait for the player, or with <see cref="ShowAsItHappens"/> something to
    /// show. False once the fight is over.
    /// </summary>
    public bool Step()
    {
        if (!Finished && !steps.MoveNext())
        {
            Finished = true;
        }

        return !Finished;
    }

    /// <summary>The creature whose shown turn began since this was last called, or null.</summary>
    public CombatantState? TakeTurnCursor()
    {
        var creature = Fight.TurnCursor;
        Fight.TurnCursor = null;
        return creature;
    }

    /// <summary>The creatures that took their second pose since this was last called.</summary>
    public IReadOnlyList<CombatantState> TakePoses() => Take(Fight.Posed);

    /// <summary>The steps made since this was last called, in order.</summary>
    public IReadOnlyList<MoveStep<CombatantState>> TakeMoves() => Take(Ai.Steps);

    /// <summary>The missiles, bolts and flames since this was last called, in order.</summary>
    public IReadOnlyList<ChampionsFlight> TakeFlights() => Take(Fight.Flights);

    /// <summary>The messages and flashes since this was last called, in order.</summary>
    public IReadOnlyList<CombatCue<CombatantState>> TakeCues() => Take(Fight.Cues.Cues);

    public void Dispose() => steps.Dispose();

    private static IReadOnlyList<T> Take<T>(List<T> list)
    {
        var taken = list.ToArray();
        list.Clear();
        return taken;
    }
}
