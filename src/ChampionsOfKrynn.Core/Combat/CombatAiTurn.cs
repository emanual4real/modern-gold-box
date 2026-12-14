using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// One creature's computer-controlled turn (combatai.pas:67-113
/// CombatAiControl), run one policy pass at a time so that a presentation
/// can show each pass before the next one reads the keyboard
/// (CheckKeystroke) or the board.
/// </summary>
public sealed class CombatAiTurn
{
    private readonly IEnumerator<CombatEncounterAction> steps;

    internal CombatAiTurn(
        CombatEncounterCoordinator coordinator,
        CombatSession session,
        CombatantState creature,
        CombatEncounterOptions options,
        bool prepare)
    {
        Session = session;
        Creature = creature;
        Options = options;
        Prepare = prepare;
        MagicEnabled = options.MagicEnabled;
        steps = coordinator.RunTurn(this).GetEnumerator();
    }

    public CombatantState Creature { get; }

    /// <summary>
    /// The quick-magic flag as the turn left it; a key read during the
    /// turn may have toggled it (combatai.pas:619-626).
    /// </summary>
    public bool MagicEnabled { get; internal set; }

    /// <summary>
    /// Space returned this creature to manual control and ended its turn
    /// (combatai.pas:635-638).
    /// </summary>
    public bool TookControl { get; internal set; }

    public bool Completed { get; private set; }

    internal CombatSession Session { get; }

    internal CombatEncounterOptions Options { get; private set; }

    /// <summary>
    /// GDVars.hostileHpPct as the last round's end left it
    /// (<see cref="CombatSession.HostileHitPointPercent"/>).
    /// </summary>
    internal int HostileHitPointPercent => Session.HostileHitPointPercent;

    internal bool Prepare { get; }

    /// <summary>
    /// The CheckKeystroke before the move/attack loop (combatai.pas:105)
    /// has been made.
    /// </summary>
    internal bool WeaponLoopChecked { get; set; }

    /// <summary>
    /// The condition-14 effects have fired this turn: combatai.pas:490
    /// AiMoveAttack triggers them once, before its passes.
    /// </summary>
    internal bool ConditionFourteenTriggered { get; set; }

    /// <summary>
    /// Runs the next policy pass and returns its action, or null once the
    /// turn is over. <paramref name="options"/> replaces the options for
    /// this and later passes (the caller's quick-magic flag and keyboard);
    /// null keeps them.
    /// </summary>
    public CombatEncounterAction? Next(
        CombatEncounterOptions? options = null)
    {
        if (Completed)
        {
            return null;
        }
        if (options is not null)
        {
            Options = options;
            MagicEnabled = options.MagicEnabled;
        }
        if (steps.MoveNext())
        {
            return steps.Current;
        }
        Completed = true;
        steps.Dispose();
        return null;
    }

    /// <summary>
    /// combatai.pas:606-648 CheckKeystroke with the options' keyboard.
    /// A bottom-line message is recorded as a session event.
    /// </summary>
    internal bool CheckKeystroke()
    {
        var key = Options.ReadKey?.Invoke() ?? CombatAiKey.None;
        var result = CombatAiKeystrokeService.Check(
            Session.Combatants,
            Creature,
            key,
            MagicEnabled,
            Options.DeveloperUnlocked ? Session.VictoryCheat : null);
        MagicEnabled = result.MagicEnabled;
        if (result.BottomLine is { } line)
        {
            Session.RecordEvent(new Events.CombatBottomLineEvent(line));
        }
        if (result.TookControl)
        {
            TookControl = true;
        }
        return result.TookControl;
    }

    internal CharacterId CreatureId => Creature.Character.Identity.Id;
}
