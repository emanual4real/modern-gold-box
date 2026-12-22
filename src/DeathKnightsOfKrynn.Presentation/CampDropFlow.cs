using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>camp.pas:CampDropMenu (799-821): the Alter menu's Drop, which lets the current member go.</summary>
public sealed partial class CampMenu
{
    public const string DropFromParty = "Drop from party? ";
    public const string BidsFarewell = "bids you farewell";
    public const string DumpedInDitch = "is dumped in a ditch";
    public const string SighOfRelief = "Breathes A sigh of relief";

    /// <summary>Raised when the last member is dropped and the player agreed to quit (camp.pas:803-808): the host ends the game.</summary>
    public Action? QuitRequested { get; set; }

    private IEnumerable<bool> DropFlow(IndexedCanvas canvas)
    {
        if (state.Current is not { } member)
        {
            yield break;
        }
        if (state.Party.Count == 1)
        {
            // camp.pas:801-809: the only member cannot be dropped without leaving the game.
            menu.OpenYesNo(canvas, QuitToDos, 1);
            mode = Mode.Question;
            yield return true;
            if (questionYes)
            {
                state.RemoveCurrent();
                QuitRequested?.Invoke();
            }
            yield break;
        }
        BeginMessage(canvas, GoneForever, wait: false);
        menu.OpenYesNo(canvas, DropFromParty, 1);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            BeginMessage(canvas, member.Enabled ? BidsFarewell : DumpedInDitch);
            yield return true;
            // chargen.pas:RemoveCreature, then the party list is drawn again.
            // Unimplemented: freeing the member's icon animation (memory).
            state.RemoveCurrent();
            DkkFrames.ClearBox(canvas, 17, 1, 38, 11);
            panel.DisplayParty(canvas, state.Party, state.CurrentIndex, InterfaceState.Camping, false);
        }
        else
        {
            BeginMessage(canvas, SighOfRelief);
            yield return true;
        }
    }
}
