namespace ModernGoldBox.Core.Combat;

/// <summary>
/// cbtacts.pas (DKK): the creatures a player's aim may cycle through (ManualAimCursor's nested BuildAimTargets, 1718, and
/// AdvanceAimTarget, 1689): those the aimer can target, nearest first, and a selection that moves through them and wraps.
/// </summary>
// Unimplemented: the moving icon between the old and the new selection (CharHlp.CombatAnimateMovingIcon) and the menu choice BuildAimTargets
// presets (GDVars.menuResetByte and selectedChoice).
public sealed class AimTargetList<TCreature>(TargetFinder<TCreature> finder)
    where TCreature : CombatCreature
{
    private readonly List<TCreature> targets = [];
    private int selectedIndex = 1;
    private TCreature? aimer;

    /// <summary>The creatures that can be aimed at, nearest first.</summary>
    public IReadOnlyList<TCreature> Targets => targets;

    /// <summary>The 1-based index of the selection.</summary>
    public int SelectedIndex => selectedIndex;

    /// <summary>The cell the selection moved from (oldX and oldY) and to (newX and newY).</summary>
    public (int OldX, int OldY, int NewX, int NewY) Cells { get; private set; }

    /// <summary>
    /// BuildAimTargets: lists every creature in the arena the aimer may target (CanTarget, never an ally), starting the selection at its
    /// current target, then selects it (AdvanceAimTarget(0)) and returns it; the aimer itself when the list holds no one else.
    /// </summary>
    public TCreature Build(TCreature character)
    {
        ArgumentNullException.ThrowIfNull(character);
        aimer = character;
        selectedIndex = 1;
        targets.Clear();
        foreach (var entry in finder.BuildTargetList(character, 255))
        {
            if (finder.CanTarget(character, entry.Target, false))
            {
                targets.Add(entry.Target);
                if (ReferenceEquals(entry.Target, character.Target))
                {
                    selectedIndex = targets.Count;
                }
            }
        }

        return Advance(0);
    }

    /// <summary>
    /// AdvanceAimTarget: moves the selection by <paramref name="delta"/> through the list, wrapping, and returns the creature selected; the
    /// previous one when the new one is off the arena (a coordinate below 0).
    /// </summary>
    // SOURCE DEFECT (C# requirement): cbtacts.pas:1697 ends the game (GameIo.ExitGame) when the list is empty, which the aimer itself
    // always prevents (a creature may always target itself); an InvalidOperationException is raised instead.
    public TCreature Advance(int delta)
    {
        if (targets.Count < 1 || aimer is null)
        {
            throw new InvalidOperationException("The aim list is empty.");
        }

        var previous = targets[selectedIndex - 1];
        selectedIndex += delta;
        if (selectedIndex == 0)
        {
            selectedIndex = targets.Count;
        }

        if (selectedIndex > targets.Count)
        {
            selectedIndex = 1;
        }

        var next = targets[selectedIndex - 1];
        if (next.X < 0 || next.Y < 0)
        {
            Cells = (previous.X, previous.Y, previous.X, previous.Y);
            return previous;
        }

        Cells = (previous.X, previous.Y, next.X, next.Y);
        return next;
    }
}
