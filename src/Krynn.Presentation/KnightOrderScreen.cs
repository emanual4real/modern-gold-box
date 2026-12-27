using Krynn.Core.Knights;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace Krynn.Presentation;

/// <summary>The knight petitioning, of one game.</summary>
public interface IKnightOrderHost
{
    KnightPetition Petition { get; }

    string Name { get; }

    /// <summary>1 for the Crown, 2 for the Sword.</summary>
    int KnightOrder { get; }

    /// <summary>The window frame behind the petition.</summary>
    void DrawWindow(IndexedCanvas canvas);

    void Advance();
}

/// <summary>chargen.pas:KnightPromotionMenu (CoK 1909-, DKK 1914-) for the member already picked.</summary>
// DECIDED (user, 2026-12-27): DKK's chargen.pas:1990-1998 offers Change whatever the petition found, so a knight who is too
// inexperienced or does not qualify can still change order; both games offer Exit alone then, as CoK does.
// DECIDED (user, 2026-12-27): both games show DKK's words (CoK's differ in capitals and full stops). DKK gdconsts.pas:595 cuts
// tooInexperiencedText to " is too inexperience"; the whole word is shown.
public sealed class KnightOrderScreen(CanvasText text, InterfaceState interfaceState, IKnightOrderHost host) : FlowScreen(text, interfaceState)
{
    /// <summary>The party menu's entry (DKK gdconsts.pas:441), for both games (user, 2026-12-27; compare/chargen.md PM-3).</summary>
    public const string MenuCaption = "Knight Change Order";

    public const string PetitioningText = "is petitioning to become a";
    public const string SwordText = "sword";
    public const string RoseText = "rose";
    public const string KnightOfThe = "knight of the ";
    public const string TooInexperiencedText = " is too inexperienced";
    public const string DoesNotQualifyText = " does not qualify.";
    public const string MayBecomeText = " may become a";
    public const string ChangeExitWords = "Change Exit";
    public const string ExitWord = "Exit";

    private const byte LightGreen = 10;
    private const byte Escape = 27;

    protected override IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        host.DrawWindow(canvas);
        var petition = host.Petition;
        if (petition == KnightPetition.Unavailable)
        {
            yield break;
        }

        var name = host.Name;
        var order = host.KnightOrder;
        Show(canvas, 19 - name.Length / 2, 3, name);
        Show(canvas, 7, 5, PetitioningText);
        var next = order == 1 ? SwordText : RoseText;
        Show(canvas, 10, 7, KnightOfThe + next);
        // The Rose's lines are centred a column to the right (CoK chargen.pas:1964-1971).
        var first = order == 1 ? 19 : 20;
        var mayBecome = petition == KnightPetition.MayBecome;
        switch (petition)
        {
            case KnightPetition.TooInexperienced:
                Show(canvas, first - (name.Length + 21) / 2, 9, name + TooInexperiencedText);
                break;
            case KnightPetition.DoesNotQualify:
                Show(canvas, first - (name.Length + 18) / 2, 9, name + DoesNotQualifyText);
                break;
            default:
                Show(canvas, 19 - (name.Length + 13) / 2, 9, name + MayBecomeText);
                Show(canvas, 10, 11, KnightOfThe + next);
                break;
        }

        while (true)
        {
            Menu.Menu.EnableChoices((byte)(mayBecome ? 1 : 0));
            Menu.Menu.SelectedChoice = 1;
            Menu.Open(canvas, "", mayBecome ? ChangeExitWords : ExitWord);
            yield return WaitForRow();
            if (Extended)
            {
                if (Answer == Escape)
                {
                    yield break;
                }
                continue;
            }
            if (mayBecome && Answer == 0)
            {
                host.Advance();
            }
            yield break;
        }
    }

    // A long name starts at the first column of the window.
    private void Show(IndexedCanvas canvas, int column, int row, string line) =>
        Text.DisplayString(canvas, Math.Max(1, column), row, LightGreen, 0, line);
}
