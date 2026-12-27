using ModernGoldBox.Core.Camp;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>camp.pas:98-165 RuleBookCheck on the screen: the frame, the question, and the reply read on the bottom line.</summary>
public sealed partial class CampMenu
{
    private const byte Yellow14 = 14;
    private CopyProtectionSession<RuleBookQuestion>? ruleBook;
    private Action<IndexedCanvas, bool>? ruleBookDone;
    private Action<IndexedCanvas>? ruleBookAbandoned;
    private StringPrompt? ruleBookReply;

    /// <summary>
    /// camp.pas:1332-1336: the question every tenth save. <paramref name="done"/> is told whether the word was given; after a pass the
    /// interface is drawn again first (camp.pas:1335), after three misses it is told at once (the source leaves the game).
    /// </summary>
    // DECIDED (user, 2026-12-24, compare/camp.md CA-22): Escape at the question abandons the check and the save in both games, as CoK's port
    // did since 2026-12-18; the source (textrend.pas ReadString) submits what was typed as a try. <paramref name="abandoned"/> is told after the
    // interface is drawn again; without it Escape is a try, as the source has it.
    public void StartRuleBook(IndexedCanvas canvas, IRandom random, Action<IndexedCanvas, bool> done, Action<IndexedCanvas>? abandoned = null)
    {
        ruleBookAbandoned = abandoned;
        ruleBook = new CopyProtectionSession<RuleBookQuestion>(() => RuleBookTable.Choose(random));
        ruleBookDone = done;
        ruleBookReply = new StringPrompt(text);
        ruleBook.Start();
        mode = Mode.RuleBook;
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        AskRuleBook(canvas);
    }

    // camp.pas:146-162: the prompts in light green at columns 3 and 19, the heading in quotes, then the reply line.
    private void AskRuleBook(IndexedCanvas canvas)
    {
        var question = ruleBook!.Question!;
        CampRuleBookScreen.DrawQuestion(canvas, text, question);
        ruleBookReply!.Begin(canvas, CampRuleBookScreen.EnterAnswer, Yellow14, 0, 20);
    }

    private void RuleBookKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (key == '\u001b' && !extended && ruleBookAbandoned is { } abandoned)
        {
            ruleBook = null;
            ruleBookDone = null;
            ruleBookAbandoned = null;
            RedrawRequested = true;
            afterRedraw = abandoned;
            mode = Mode.Pause;
            return;
        }

        if (ruleBookReply!.PressKey(canvas, key, extended) is not { } reply)
        {
            return;
        }
        ruleBook!.Submit(reply);
        if (!ruleBook.Complete)
        {
            AskRuleBook(canvas);
            return;
        }
        var passed = ruleBook.Passed;
        var done = ruleBookDone!;
        ruleBook = null;
        ruleBookDone = null;
        if (!passed)
        {
            mode = Mode.Pause;
            done(canvas, false);
            return;
        }
        // CharHlp.DisplayNoncombatInterface, then the save goes on.
        RedrawRequested = true;
        afterRedraw = c => done(c, true);
        mode = Mode.Pause;
    }
}
