using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// A fight in progress (combat.pas:CombatMain, 98-136): the host plays it a step at a time with <see cref="Step"/>, showing each turn,
/// or leaves it, and the machine plays it out when it goes on. The creatures are in the order CombatStart placed them.
/// </summary>
public sealed class FightSession : ModernGoldBox.Core.Combat.ICombatScene<RoundCreature>, IDisposable
{
    private readonly ModernGoldBox.Core.Combat.PausableSteps steps;
    private readonly Action finish;
    private readonly ManualHook manual;

    internal FightSession(CombatLoop loop, IReadOnlyList<RoundCreature> creatures, CombatState state, CombatMap map, ManualHook manual, Action finish)
    {
        this.manual = manual;
        Map = map;
        Loop = loop;
        Creatures = creatures;
        State = state;
        this.finish = finish;
        steps = new(loop.Steps());
    }

    /// <summary>The loop, for its team counts and turn.</summary>
    public CombatLoop Loop { get; }

    /// <summary>The creatures of the fight, party first.</summary>
    public IReadOnlyList<RoundCreature> Creatures { get; }

    public CombatState State { get; }

    /// <summary>The arena, as the view reads it.</summary>
    public ModernGoldBox.Core.Combat.CombatArenaGrid Arena => State.Arena;

    /// <summary>
    /// The player's control of the party's turns (combat.pas:ManualControl); with none the computer plays every turn. Set before the first
    /// <see cref="Step"/>.
    /// </summary>
    public IManualControl? Manual
    {
        get => manual.Control;
        set => manual.Control = value;
    }

    /// <summary>The arena's view of the fight: which cell the 7 by 7 view starts at, and where each creature stands in it.</summary>
    public CombatMap Map { get; }

    /// <summary>The knights who led an NPC as the fight began (known once the first <see cref="Step"/> has run); the first pair is announced.</summary>
    public IReadOnlyList<(RoundCreature Leader, RoundCreature Led)> Leadership => manual.Leadership;

    /// <summary>The CPIC picture each monster's combat icon is, by the creature's icon slot (Appearance.PartyOrder): the script's LOAD MONSTER picture (eclvm.pas:429).</summary>
    public IReadOnlyDictionary<int, byte> MonsterIcons { get; internal init; } = new Dictionary<int, byte>();

    /// <summary>The party's index of a creature of the fight, or -1 for a monster.</summary>
    public Func<RoundCreature, int> PartyIndexOf { get; internal init; } = _ => -1;

    /// <summary>The creatures that took their second pose (attacked or cast) since the last call; the host shows it for a moment.</summary>
    public Func<IReadOnlyList<RoundCreature>> TakePoses { get; internal init; } = () => [];

    /// <summary>The creature whose shown turn began since this was last called (it wears the cursor), or null.</summary>
    public Func<RoundCreature?> TakeTurnCursor { get; internal init; } = () => null;

    /// <summary>The steps creatures made, and the screen shows (cbtacts.pas:CombatMoveCreature), since this was last called, in order.</summary>
    public Func<IReadOnlyList<MoveStep>> TakeMoves { get; internal init; } = () => [];

    /// <summary>The messages and flashes of the turn's effects since this was last called, in order.</summary>
    public Func<IReadOnlyList<CombatCue>> TakeCues { get; internal init; } = () => [];

    /// <summary>The missiles that flew (cbtacts.pas:AnimateMissile) since this was last called, in order.</summary>
    public Func<IReadOnlyList<MissileFlight>> TakeFlights { get; internal init; } = () => [];

    /// <summary>Writes the party members of the fight into the party's own list.</summary>
    public Action PushParty { get; internal init; } = () => { };

    /// <summary>Takes the party members of the fight back from the party's own list.</summary>
    public Action PullParty { get; internal init; } = () => { };

    /// <summary>The fight has ended and the party and monsters have taken back what it changed.</summary>
    public bool Finished { get; private set; }

    /// <summary>
    /// Makes <see cref="Step"/> also stop at each thing a screen shows (a step, a pose, a missile, a message), as the source draws it and
    /// goes on; <see cref="Showing"/> is true at such a stop. Set before the first <see cref="Step"/>.
    /// </summary>
    public bool ShowAsItHappens
    {
        set => Shown(value ? steps.Pause : null);
    }

    /// <summary>True when the last <see cref="Step"/> stopped in the middle of a turn to have something shown.</summary>
    public bool Showing => steps.Paused;

    internal Action<Action?> Shown { get; init; } = _ => { };

    /// <summary>Gives up a fight the screen leaves unfinished.</summary>
    public void Dispose() => steps.Dispose();

    /// <summary>
    /// Plays to the next stop: the end of a creature's turn, a wait for the player, or with <see cref="ShowAsItHappens"/> something to
    /// show. False once the fight is over.
    /// </summary>
    public bool Step()
    {
        if (Finished)
        {
            return false;
        }
        if (steps.MoveNext())
        {
            return true;
        }
        Finished = true;
        finish();
        return false;
    }

    /// <summary>Plays what is left of the fight.</summary>
    public void RunToEnd()
    {
        while (Step())
        {
        }
    }
}
