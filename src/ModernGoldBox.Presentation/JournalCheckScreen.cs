using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Presentation;

/// <summary>
/// copyprot.pas:CopyProtection on the screen (CoK 50-106, DKK 33-89), the question asked after the party menu: the frame, the journal
/// question in light green at columns 3 and 19 on rows 2, 4 and 6, and the reply read on the bottom line. The layout is the same in both
/// games; the frame and the questions are each game's.
/// </summary>
public sealed class JournalCheckScreen(CanvasText text, Func<JournalQuestion> choose, Action<IndexedCanvas> drawFrame)
{
    private const byte LightGreen = 10;
    private const byte Yellow = 14;
    private const byte MaximumReply = 20;

    private readonly CopyProtectionSession<JournalQuestion> session = new(choose, freshQuestionEachTry: true);
    private readonly StringPrompt reply = new(text);

    public void Start(IndexedCanvas canvas)
    {
        session.Start();
        drawFrame(canvas);
        Ask(canvas);
    }

    /// <summary>
    /// One key. Returns null while the question stands; then true for a right word, or false after three misses (the source leaves the
    /// game).
    /// </summary>
    public bool? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (reply.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }

        session.Submit(answer);
        if (session.Complete)
        {
            return session.Passed;
        }

        Ask(canvas);
        return null;
    }

    private void Ask(IndexedCanvas canvas)
    {
        var question = session.Question!;
        text.DisplayString(canvas, 3, 2, LightGreen, 0, " what is word # ");
        text.DisplayString(canvas, 19, 2, LightGreen, 0, question.WordNumber + "    ");
        text.DisplayString(canvas, 3, 4, LightGreen, 0, " of journal entry # " + question.Entry + "     ");
        text.DisplayString(canvas, 3, 6, LightGreen, 0, " (journal, page " + question.PageNumber + ")?      ");
        reply.Begin(canvas, "Enter ", Yellow, 0, MaximumReply);
    }
}
