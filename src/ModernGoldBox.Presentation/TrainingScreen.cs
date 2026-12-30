using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

public enum TrainingRefusal
{
    None,
    Unconscious,
    ClassNotTrained,
    NotEnoughExperience,

    /// <summary>The character cannot pay the fee, in a game that asks one (PoR OVL16.PAS:1236-1242).</summary>
    CannotPay,
}

/// <summary>What the trainer finds: a refusal, or the classes that would gain a level, each as its new level and name ("2 Fighter").</summary>
public sealed record TrainingOffer(TrainingRefusal Refusal, IReadOnlyList<string> Becoming);

/// <summary>The character in training of one game.</summary>
public interface ITrainingHost
{
    /// <summary>The checks of the current member, including what a visit does to the experience.</summary>
    TrainingOffer Plan();

    /// <summary>The length of the current member's name.</summary>
    int NameLength { get; }

    void DrawName(IndexedCanvas canvas, int column, int row);

    /// <summary>Gives the offered levels; true when the player is to choose a spell.</summary>
    bool LevelUp();

    /// <summary>The spells to choose from, level headings among them; empty when there are none.</summary>
    IReadOnlyList<VerticalMenuRow> LearnableSpells();

    /// <summary>Learns the spell at <paramref name="entry"/>, counting the rows of <see cref="LearnableSpells"/> that are not headings.</summary>
    void Learn(int entry);

    /// <summary>The frame of the spell list and the name on it, highlighted.</summary>
    void DrawSpellWindow(IndexedCanvas canvas);

    double MessageMilliseconds { get; }
}

/// <summary>chargen.pas:TrainingMenu (CoK 1665-1828, DKK 1646-1816) for the member already picked, and the new spell it asks for.</summary>
// DECIDED (user, 2026-12-27): both games show DKK's words (CoK's differ in capitals).
// DECIDED (user, 2026-12-26): DKK gdconsts.pas:575 cuts notEnoughExperienceText to "not enough experienc"; the whole word is shown.
// PORT DEFECT: CoK chargen.pas:1703, 1763-1767 and DKK chargen.pas:1673-1675, 1732 and 1736 print their refusals in yellow; they
// show in the bottom line's own colour.
public sealed class TrainingScreen(CanvasText text, InterfaceState interfaceState, ITrainingHost host) : FlowScreen(text, interfaceState)
{
    public const string ConsciousTrainingMessage = "we only train conscious people";
    public const string ClassTrainingMessage = "we don't train that class here";
    public const string NotEnoughExperience = "not enough experience";
    public const string CannotPayMessage = "training costs 1000 gp.";
    public const string WillBecome = " will become:";
    public const string ALevel = "    a level ";
    public const string AndALevel = "and a level ";
    public const string WishToTrainQuery = "do you wish to train? ";
    public const string Congratulations = "congratulations...";

    public const string SpellsToChoose = "Spells to Choose";
    public const string LearnWord = "Learn";

    private const byte LightGreen = 10;

    /// <summary>True while the list of spells is up, which takes the whole screen.</summary>
    public bool ShowsSpellList { get; private set; }

    protected override IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        ShowsSpellList = false;
        var offer = host.Plan();
        if (offer.Refusal != TrainingRefusal.None)
        {
            var message = offer.Refusal switch
            {
                TrainingRefusal.Unconscious => ConsciousTrainingMessage,
                TrainingRefusal.ClassNotTrained => ClassTrainingMessage,
                TrainingRefusal.CannotPay => CannotPayMessage,
                _ => NotEnoughExperience,
            };
            foreach (var step in BottomLine(canvas, message, host.MessageMilliseconds))
            {
                yield return step;
            }
            yield break;
        }

        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        host.DrawName(canvas, 4, 4);
        Text.DisplayString(canvas, host.NameLength + 4, 4, LightGreen, 0, WillBecome);
        var row = 4;
        foreach (var level in offer.Becoming)
        {
            row++;
            Text.DisplayString(canvas, 6, row, LightGreen, 0, (row == 5 ? ALevel : AndALevel) + level);
        }

        // DECIDED (user, 2026-12-27): CoK's YesNoMenu starts on No (menucore.pas:742-751), DKK's on Yes here; both start on Yes.
        Menu.OpenYesNo(canvas, WishToTrainQuery, 0);
        yield return WaitForQuestion();
        if (Answer != 0)
        {
            yield break;
        }

        foreach (var step in BottomLine(canvas, Congratulations, host.MessageMilliseconds))
        {
            yield return step;
        }
        if (!host.LevelUp() || host.LearnableSpells() is not { Count: > 0 } spells)
        {
            yield break;
        }

        // chargen.pas (CoK 1811-1816, DKK 1766-1778): viewchar.pas:SpellMenu(4, 4) until a spell is chosen, the cursor kept.
        ShowsSpellList = true;
        host.DrawSpellWindow(canvas);
        Text.DisplayString(canvas, host.NameLength + 4, 1, LightGreen, 0, SpellsToChoose);
        var list = new VerticalMenuView(Text, Menu, new MenuClickContext());
        var (top, index) = (0, 0);
        while (true)
        {
            Menu.Menu.EnableChoices(0);
            Menu.Menu.SelectedChoice = 1;
            list.Open(canvas, SpellPreparationScreen.ChooseSpellQuery, LearnWord, spells, 1, 5, 38, 22, false, 0, top, index, true);
            yield return WaitForList(list);
            if (ListResult is { Key: 0, Row: { } chosen })
            {
                host.Learn(spells.Take(chosen).Count(spell => !spell.Heading));
                yield break;
            }
            (top, index) = (list.Top, list.Index);
        }
    }
}
