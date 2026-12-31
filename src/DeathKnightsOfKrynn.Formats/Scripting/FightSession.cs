using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// A fight in progress (combat.pas:CombatMain, 98-136): the host plays it a step at a time with <see cref="Step"/>, showing each turn,
/// or leaves it, and the machine plays it out when it goes on. The creatures are in the order CombatStart placed them.
/// </summary>
public sealed class FightSession : ModernGoldBox.Core.Combat.SteppedFight, ModernGoldBox.Core.Combat.ICombatScene<RoundCreature>
{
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
        Play(loop.Steps());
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

    /// <summary>The commands of the fight's creatures, which also name their readied weapons.</summary>
    public ManualActions? Actions => manual.Actions;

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

    internal Action<Action?> Shown { get; init; } = _ => { };

    protected override void SetPresenter(Action? present) => Shown(present);

    // The party and monsters take back what the fight changed.
    protected override void Finish() => finish();

    /// <summary>Plays what is left of the fight.</summary>
    public void RunToEnd()
    {
        while (Step())
        {
        }
    }
}
