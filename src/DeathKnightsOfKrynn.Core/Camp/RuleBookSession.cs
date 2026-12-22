using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>One question of camp.pas:98-165 RuleBookCheck: word <see cref="WordNumber"/> after the heading <see cref="Heading"/> (rule book, page <see cref="Page"/>).</summary>
public sealed record RuleBookQuestion(byte WordNumber, byte Page, string Heading, string Answer);

/// <summary>
/// camp.pas:98-165 RuleBookCheck (DKK): the table gdconsts.pas:177-212 copyProtectionData (five rows of 82 bytes, which camp.pas:22-36 views as
/// TEncodedRow) and the asking, up to three times, of one random word of one random heading. Each letter is stored as its code less 40
/// less the length of the word.
/// </summary>
public sealed class RuleBookSession(IRandom random)
{
    public const string PromptWord = " what is word # ";
    public const string PromptHeading = " after the heading ";
    public const string PromptPage = " (rule book, page ";
    public const string EnterAnswer = "Enter ";
    public const int Attempts = 3;

    private const int RowLength = 82;
    private const int WordLength = 12;
    private const int WordsOffset = 11;
    private const int PageOffset = 21;
    private const int WordNumberOffset = 10;

    // gdconsts.pas:177-212.
    private static readonly byte[] Table =
    [
        12, 21, 26, 32, 30, 27, 16, 33, 15, 32, 21, 27, 26, 0, 0, 0, 0, 0, 0, 0, 0, 1,
        1, 7, 40, 22, 29, 20, 32, 30, 22, 0, 0, 0, 2, 2, 42, 37, 0, 0, 0, 0, 0, 0,
        0, 0, 4, 8, 31, 22, 22, 25, 19, 25, 17, 28, 0, 0, 5, 8, 17, 20, 38, 17, 30, 19,
        21, 20, 0, 0, 9, 8, 19, 31, 29, 32, 37, 36, 21, 34, 0, 0, 17, 9, 12, 14, 16, 21,
        21, 16, 21, 14, 231, 27, 22, 231, 23, 19, 8, 32, 0, 0, 0, 2, 2, 4, 33, 41, 39, 40,
        0, 0, 0, 0, 0, 0, 3, 4, 32, 35, 21, 24, 0, 0, 0, 0, 0, 0, 6, 4, 27, 21,
        33, 25, 0, 0, 0, 0, 0, 0, 8, 8, 23, 21, 30, 21, 34, 17, 36, 21, 0, 0, 10, 3,
        22, 35, 25, 0, 0, 0, 0, 0, 0, 0, 11, 14, 17, 35, 18, 27, 33, 34, 31, 22, 27, 20,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 6, 1, 5, 20, 25, 39, 24, 37, 0, 0, 0, 0, 0,
        3, 2, 43, 38, 0, 0, 0, 0, 0, 0, 0, 0, 4, 4, 45, 35, 41, 38, 0, 0, 0, 0,
        0, 0, 5, 5, 35, 20, 37, 39, 44, 0, 0, 0, 0, 0, 7, 7, 35, 22, 18, 21, 26, 31,
        24, 0, 0, 0, 12, 15, 21, 34, 21, 24, 21, 38, 13, 32, 21, 27, 26, 0, 0, 0, 0, 0,
        0, 0, 0, 9, 2, 8, 32, 34, 31, 38, 25, 20, 21, 35, 0, 0, 3, 4, 33, 21, 34, 45,
        0, 0, 0, 0, 0, 0, 5, 8, 35, 21, 34, 38, 25, 19, 21, 35, 0, 0, 7, 5, 26, 34,
        34, 23, 38, 0, 0, 0, 0, 0, 10, 5, 38, 27, 34, 35, 38, 0, 0, 0, 0, 0, 10, 19,
        28, 17, 29, 35, 28, 34, 19, 32, 33, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 10, 1, 4,
        43, 28, 25, 34, 0, 0, 0, 0, 0, 0, 5, 6, 19, 21, 36, 33, 37, 37, 0, 0, 0, 0,
        6, 8, 29, 31, 30, 35, 36, 21, 34, 35, 0, 0, 8, 4, 34, 36, 23, 39, 0, 0, 0, 0,
        0, 0, 11, 6, 33, 21, 21, 39, 36, 37, 0, 0, 0, 0,
    ];

    private int headingIndex;
    private int wordIndex;
    private int attempt;

    /// <summary>The question being asked, or null before <see cref="Start"/> and after the check ends.</summary>
    public RuleBookQuestion? Question { get; private set; }

    /// <summary>True when a reply was right.</summary>
    public bool Passed { get; private set; }

    /// <summary>True when the check has ended: passed, or three wrong replies.</summary>
    public bool Complete { get; private set; }

    /// <summary>camp.pas:139-140: the heading and the word are chosen once, then asked again on each wrong reply.</summary>
    public void Start()
    {
        headingIndex = random.Next(0, 4) + 1;
        wordIndex = random.Next(0, 4) + 1;
        attempt = 1;
        Passed = false;
        Complete = false;
        Question = Ask();
    }

    /// <summary>camp.pas:164-165: the reply (in upper case, as TextRend.ReadString returns it) against the answer.</summary>
    public void Submit(string reply)
    {
        if (Question is null)
        {
            throw new InvalidOperationException("No rule-book question is asked.");
        }
        if (string.Equals(reply, Question.Answer, StringComparison.Ordinal))
        {
            Passed = true;
            Complete = true;
            Question = null;
            return;
        }
        if (attempt >= Attempts)
        {
            Complete = true;
            Question = null;
            return;
        }
        attempt++;
        Question = Ask();
    }

    // camp.pas:146-153: the word number is metaWords[wordIndex].wordNo (the record that starts the row), the page is data[21].
    // SOURCE DEFECT: camp.pas:148-151 read metaWords and words as arrays [0..4] with an index of 1..5, so an index of 5 reads one record past
    // the last; it stays inside the 82-byte row, so the read is kept as it is.
    private RuleBookQuestion Ask()
    {
        var row = (headingIndex - 1) * RowLength;
        return new RuleBookQuestion(
            Table[row + wordIndex * WordLength + WordNumberOffset],
            Table[row + PageOffset],
            Decode(row),
            Decode(row + WordsOffset + wordIndex * WordLength));
    }

    // camp.pas:104-128 DecodeAnswer: count letters after the count byte, each the byte plus 40 plus the count, as a Byte.
    private static string Decode(int start)
    {
        var count = unchecked((sbyte)Table[start]);
        var letters = new char[Math.Max((int)count, 0)];
        for (var index = 1; index <= count; index++)
        {
            letters[index - 1] = (char)unchecked((byte)(unchecked((sbyte)Table[start + index]) + 40 + count));
        }
        return new string(letters);
    }
}
