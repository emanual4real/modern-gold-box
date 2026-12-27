using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Presentation;

/// <summary>
/// camp.pas:RuleBookCheck on the screen (CoK 140-166, DKK 146-164): the question in light green at columns 3 and 19, the heading in quotes
/// and the page line, and the reply read on the bottom line in yellow with the typed letters in white. The frame, the questions and the answers
/// are each game's; the layout is the same in both.
/// </summary>
public static class CampRuleBookScreen
{
    public const string PromptWord = " what is word # ";
    public const string PromptHeading = " after the heading ";
    public const string EnterAnswer = "Enter ";
    private const byte LightGreen = 10;
    private const byte Yellow = 14;
    private const byte White = 15;

    /// <summary>The question, ending in its page line.</summary>
    public static void DrawQuestion(IndexedCanvas canvas, CanvasText text, RuleBookQuestion question)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(question);
        text.DisplayString(canvas, 3, 2, LightGreen, 0, PromptWord);
        text.DisplayString(canvas, 19, 2, LightGreen, 0, question.WordNumber + "    ");
        text.DisplayString(canvas, 3, 4, LightGreen, 0, PromptHeading);
        text.DisplayString(canvas, 3, 6, LightGreen, 0, new string(' ', 34));
        text.DisplayString(canvas, 3, 6, LightGreen, 0, "\"" + question.Heading + "\"");
        text.DisplayString(canvas, 3, 8, LightGreen, 0, $" ({(question.Journal ? "journal" : "rule book")}, page {question.PageNumber})?     ");
    }

    /// <summary>textrend.pas:ReadString: the query on the bottom line, and the reply from one cell after it (the source's gap).</summary>
    public static void DrawReply(IndexedCanvas canvas, CanvasText text, string reply)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        text.DisplayString(canvas, 0, 24, Yellow, 0, EnterAnswer);
        text.DisplayString(canvas, EnterAnswer.Length + 1, 24, White, 0, reply);
    }
}
