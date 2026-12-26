using Krynn.Core.Knights;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:KnightPromotionMenu (1914-): the party menu's Knight Change Order, a knight's petition for the next order.</summary>
// SOURCE DEFECT: chargen.pas:1990-1998 offer Change whatever the petition found, so a knight who is too inexperienced or does not qualify can
// still change order; kept as it is.
// SOURCE DEFECT: gdconsts.pas:595 declares tooInexperiencedText as String[20] and gives it more, so it reads " is too inexperience".
public sealed partial class CampMenu
{
    public const string PetitioningText = "is petitioning to become a";
    public const string SwordText = "sword";
    public const string RoseText = "rose";
    public const string KnightOfThe = "knight of the ";
    public const string TooInexperiencedText = " is too inexperience";
    public const string DoesNotQualifyText = " does not qualify.";
    public const string MayBecomeText = " may become a";
    public const string ChangeExitWords = "Change Exit";

    private IEnumerable<bool> KnightOrderFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is not { } character)
        {
            yield break;
        }
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        var petition = CharGenRules.Petition(character);
        if (petition == KnightPetition.Unavailable)
        {
            yield break;
        }
        var name = character.Identity.Name;
        var order = character.Identity.KnightOrder;
        text.DisplayString(canvas, 19 - name.Length / 2, 3, LightGreen, 0, name);
        text.DisplayString(canvas, 7, 5, LightGreen, 0, PetitioningText);
        var next = order == 1 ? SwordText : RoseText;
        text.DisplayString(canvas, 10, 7, LightGreen, 0, KnightOfThe + next);
        var first = order == 1 ? 19 : 20;
        switch (petition)
        {
            case KnightPetition.TooInexperienced:
                text.DisplayString(canvas, first - (name.Length + 21) / 2, 9, LightGreen, 0, name + TooInexperiencedText);
                break;
            case KnightPetition.DoesNotQualify:
                text.DisplayString(canvas, first - (name.Length + 18) / 2, 9, LightGreen, 0, name + DoesNotQualifyText);
                break;
            default:
                text.DisplayString(canvas, 19 - (name.Length + 13) / 2, 9, LightGreen, 0, name + MayBecomeText);
                text.DisplayString(canvas, 10, 11, LightGreen, 0, KnightOfThe + next);
                break;
        }
        while (true)
        {
            menu.Menu.EnableChoices(1);
            menu.Menu.SelectedChoice = 1;
            menu.Open(canvas, "", ChangeExitWords);
            mode = Mode.Choice;
            yield return true;
            if (!choiceExtended && choiceAnswer == 0)
            {
                CharGenRules.AdvanceKnightOrder(state.Current!, state.BaseItems);
                yield break;
            }
            if ((!choiceExtended && choiceAnswer == 1) || (choiceExtended && choiceAnswer == Escape))
            {
                yield break;
            }
        }
    }
}
