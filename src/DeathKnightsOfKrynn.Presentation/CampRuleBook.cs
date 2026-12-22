using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>camp.pas:98-165 RuleBookCheck on the screen: the frame, the question, and the reply read on the bottom line.</summary>
public sealed partial class CampMenu
{
    private const byte Yellow14 = 14;
    private RuleBookSession? ruleBook;
    private Action<IndexedCanvas, bool>? ruleBookDone;
    private StringPrompt? ruleBookReply;

    /// <summary>
    /// camp.pas:1332-1336: the question every tenth save. <paramref name="done"/> is told whether the word was given; after a pass the
    /// interface is drawn again first (camp.pas:1335), after three misses it is told at once (the source leaves the game).
    /// </summary>
    public void StartRuleBook(IndexedCanvas canvas, IRandom random, Action<IndexedCanvas, bool> done)
    {
        ruleBook = new RuleBookSession(random);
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
        text.DisplayString(canvas, 3, 2, LightGreen, 0, RuleBookSession.PromptWord);
        text.DisplayString(canvas, 19, 2, LightGreen, 0, question.WordNumber + "    ");
        text.DisplayString(canvas, 3, 4, LightGreen, 0, RuleBookSession.PromptHeading);
        text.DisplayString(canvas, 3, 6, LightGreen, 0, new string(' ', 34));
        text.DisplayString(canvas, 3, 6, LightGreen, 0, "\"" + question.Heading + "\"");
        text.DisplayString(canvas, 3, 8, LightGreen, 0, RuleBookSession.PromptPage + question.Page + ")?" + "     ");
        ruleBookReply!.Begin(canvas, RuleBookSession.EnterAnswer, Yellow14, 0, 20);
    }

    private void RuleBookKey(IndexedCanvas canvas, char key, bool extended)
    {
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
