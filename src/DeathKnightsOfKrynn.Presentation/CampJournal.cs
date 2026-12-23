using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>copyprot.pas:33-89 CopyProtection on the screen: the frame, the journal question, and the reply read on the bottom line.</summary>
public sealed partial class CampMenu
{
    private CopyProtectionSession? journal;
    private Action<IndexedCanvas, bool>? journalDone;

    /// <summary>
    /// fixmain.pas:73-78: the question after the party menu. <paramref name="done"/> is told whether the word was given; after
    /// three misses it is told false (the source leaves the game).
    /// </summary>
    public void StartJournal(IndexedCanvas canvas, IRandom random, Action<IndexedCanvas, bool> done)
    {
        journal = new CopyProtectionSession(random);
        journalDone = done;
        ruleBookReply = new StringPrompt(text);
        journal.Start();
        mode = Mode.Journal;
        IsOpen = true;
        // copyprot.pas:54: Border.DrawWindowFrame(0).
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        AskJournal(canvas);
    }

    // copyprot.pas:70-80: the prompts in light green at columns 3 and 19, rows 2, 4 and 6, then the reply line.
    private void AskJournal(IndexedCanvas canvas)
    {
        var question = journal!.Question!;
        text.DisplayString(canvas, 3, 2, LightGreen, 0, CopyProtectionSession.PromptWord);
        text.DisplayString(canvas, 19, 2, LightGreen, 0, question.WordNumber + "    ");
        text.DisplayString(canvas, 3, 4, LightGreen, 0, CopyProtectionSession.PromptEntry + question.Entry + "     ");
        text.DisplayString(canvas, 3, 6, LightGreen, 0, CopyProtectionSession.PromptPage + question.Page + ")?      ");
        ruleBookReply!.Begin(canvas, CopyProtectionSession.EnterAnswer, Yellow14, 0, 20);
    }

    private void JournalKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (ruleBookReply!.PressKey(canvas, key, extended) is not { } reply)
        {
            return;
        }
        journal!.Submit(reply);
        if (!journal.Complete)
        {
            AskJournal(canvas);
            return;
        }
        var passed = journal.Passed;
        var done = journalDone!;
        journal = null;
        journalDone = null;
        IsOpen = false;
        mode = Mode.Pause;
        done(canvas, passed);
    }
}
