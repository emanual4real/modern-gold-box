using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>One question of copyprot.pas:33-89: word <see cref="WordNumber"/> of journal entry <see cref="Entry"/> (journal, page <see cref="Page"/>).</summary>
public sealed record JournalQuestion(byte WordNumber, byte Entry, byte Page, string Answer);

/// <summary>
/// copyprot.pas:33-89 CopyProtection (DKK), the startup question asked after the party menu (fixmain.pas:73-78): a random word of the
/// journal that came with the game, asked up to three times with a fresh question after each wrong reply. The table is
/// gdconsts.pas:27-100 journalWords; each letter is stored as its code less 40 less the length of the word.
/// </summary>
public sealed class CopyProtectionSession(IRandom random)
{
    public const string PromptWord = " what is word # ";
    public const string PromptEntry = " of journal entry # ";
    public const string PromptPage = " (journal, page ";
    public const string EnterAnswer = "Enter ";
    public const int Attempts = 3;
    private const int CipherBias = 40;

    // gdconsts.pas journalWords: page, entry, word number, word length, ten stored letters. Row 0 is never asked (its bytes run 63..75).
    private static readonly (byte Page, byte Entry, byte Word, byte Length, byte[] Chars)[] Words =
    [
        (63, 64, 65, 66, new byte[] { 67, 68, 69, 70, 71, 72, 73, 74, 75, 0 }),
        (33, 1, 3, 5, new byte[] { 22, 37, 34, 34, 30, 0, 0, 0, 0, 0 }),
        (33, 2, 6, 5, new byte[] { 42, 20, 41, 24, 38, 0, 0, 0, 0, 0 }),
        (33, 3, 2, 9, new byte[] { 20, 39, 31, 27, 30, 34, 24, 30, 29, 0 }),
        (33, 4, 5, 5, new byte[] { 25, 31, 28, 24, 38, 0, 0, 0, 0, 0 }),
        (33, 5, 10, 7, new byte[] { 28, 18, 29, 18, 30, 18, 31, 0, 0, 0 }),
        (34, 6, 5, 5, new byte[] { 38, 30, 34, 32, 35, 0, 0, 0, 0, 0 }),
        (34, 7, 7, 6, new byte[] { 26, 23, 36, 33, 27, 21, 0, 0, 0, 0 }),
        (35, 8, 5, 4, new byte[] { 34, 21, 33, 25, 0, 0, 0, 0, 0, 0 }),
        (35, 9, 8, 7, new byte[] { 36, 38, 21, 38, 29, 37, 32, 0, 0, 0 }),
        (35, 10, 3, 7, new byte[] { 40, 22, 29, 20, 32, 30, 22, 0, 0, 0 }),
        (36, 11, 1, 4, new byte[] { 33, 21, 45, 21, 0, 0, 0, 0, 0, 0 }),
        (36, 12, 5, 5, new byte[] { 25, 28, 37, 38, 39, 0, 0, 0, 0, 0 }),
        (36, 14, 4, 6, new byte[] { 37, 34, 36, 27, 38, 23, 0, 0, 0, 0 }),
        (36, 15, 8, 7, new byte[] { 40, 22, 29, 20, 32, 30, 22, 0, 0, 0 }),
        (37, 16, 5, 6, new byte[] { 37, 26, 19, 29, 23, 37, 0, 0, 0, 0 }),
        (37, 17, 7, 6, new byte[] { 37, 21, 36, 23, 19, 31, 0, 0, 0, 0 }),
        (37, 18, 1, 4, new byte[] { 39, 21, 27, 25, 0, 0, 0, 0, 0, 0 }),
        (37, 19, 4, 3, new byte[] { 34, 22, 35, 0, 0, 0, 0, 0, 0, 0 }),
        (38, 20, 2, 5, new byte[] { 23, 42, 20, 37, 25, 0, 0, 0, 0, 0 }),
        (38, 21, 6, 6, new byte[] { 30, 23, 19, 22, 23, 36, 0, 0, 0, 0 }),
        (38, 22, 7, 8, new byte[] { 19, 25, 36, 25, 42, 21, 30, 35, 0, 0 }),
        (39, 23, 5, 7, new byte[] { 19, 22, 29, 26, 22, 39, 22, 0, 0, 0 }),
        (39, 24, 6, 4, new byte[] { 26, 21, 39, 40, 0, 0, 0, 0, 0, 0 }),
        (39, 25, 3, 3, new byte[] { 29, 26, 39, 0, 0, 0, 0, 0, 0, 0 }),
        (39, 26, 4, 3, new byte[] { 36, 33, 25, 0, 0, 0, 0, 0, 0, 0 }),
        (39, 27, 9, 7, new byte[] { 18, 31, 42, 30, 32, 35, 22, 0, 0, 0 }),
        (40, 28, 3, 6, new byte[] { 37, 38, 36, 23, 23, 38, 0, 0, 0, 0 }),
        (40, 29, 4, 5, new byte[] { 23, 37, 24, 20, 32, 0, 0, 0, 0, 0 }),
        (40, 30, 8, 4, new byte[] { 23, 25, 32, 32, 0, 0, 0, 0, 0, 0 }),
        (41, 32, 9, 5, new byte[] { 32, 24, 39, 20, 31, 0, 0, 0, 0, 0 }),
        (41, 33, 3, 5, new byte[] { 38, 24, 20, 39, 38, 0, 0, 0, 0, 0 }),
        (42, 34, 10, 4, new byte[] { 25, 45, 25, 39, 0, 0, 0, 0, 0, 0 }),
        (42, 35, 1, 7, new byte[] { 35, 22, 18, 21, 26, 31, 24, 0, 0, 0 }),
        (42, 36, 8, 10, new byte[] { 33, 35, 33, 30, 23, 17, 23, 29, 35, 33 }),
        (43, 39, 3, 5, new byte[] { 41, 34, 28, 22, 24, 0, 0, 0, 0, 0 }),
        (43, 41, 6, 4, new byte[] { 21, 38, 33, 45, 0, 0, 0, 0, 0, 0 }),
        (44, 42, 4, 6, new byte[] { 20, 36, 39, 38, 23, 37, 0, 0, 0, 0 }),
        (44, 43, 3, 7, new byte[] { 21, 22, 36, 33, 18, 26, 35, 0, 0, 0 }),
        (45, 45, 9, 6, new byte[] { 38, 23, 31, 34, 30, 23, 0, 0, 0, 0 }),
        (46, 46, 5, 8, new byte[] { 32, 17, 28, 17, 20, 25, 30, 21, 0, 0 }),
        (46, 50, 5, 6, new byte[] { 38, 39, 32, 32, 23, 30, 0, 0, 0, 0 }),
        (47, 51, 5, 5, new byte[] { 25, 34, 40, 33, 23, 0, 0, 0, 0, 0 }),
        (47, 53, 6, 4, new byte[] { 31, 29, 34, 27, 0, 0, 0, 0, 0, 0 }),
        (48, 55, 10, 5, new byte[] { 21, 34, 33, 24, 38, 0, 0, 0, 0, 0 }),
        (49, 58, 6, 5, new byte[] { 37, 24, 20, 23, 38, 0, 0, 0, 0, 0 }),
        (49, 60, 4, 6, new byte[] { 37, 32, 19, 29, 23, 37, 0, 0, 0, 0 }),
        (50, 61, 9, 7, new byte[] { 36, 25, 18, 21, 32, 40, 36, 0, 0, 0 }),
        (50, 64, 3, 7, new byte[] { 39, 26, 36, 26, 37, 32, 35, 0, 0, 0 }),
        (51, 66, 4, 4, new byte[] { 24, 21, 38, 31, 0, 0, 0, 0, 0, 0 }),
    ];

    private int attempt;

    /// <summary>The number of rows in the table, row 0 included.</summary>
    public static int RowCount => Words.Length;

    /// <summary>The question being asked, or null before <see cref="Start"/> and after the check ends.</summary>
    public JournalQuestion? Question { get; private set; }

    /// <summary>True when a reply matched.</summary>
    public bool Passed { get; private set; }

    /// <summary>True when the check has ended: passed, or three wrong replies.</summary>
    public bool Complete { get; private set; }

    /// <summary>copyprot.pas:55-60: the first question, with the attempt count at 1.</summary>
    public void Start()
    {
        attempt = 1;
        Passed = false;
        Complete = false;
        Question = Ask();
    }

    /// <summary>copyprot.pas:80-88: the reply (in upper case, as TextRend.ReadString returns it) against the decoded word.</summary>
    public void Submit(string reply)
    {
        if (Question is null)
        {
            throw new InvalidOperationException("No journal question is asked.");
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

    // copyprot.pas:65-70: Random(rows - 1) + 1 picks row 1..49 of 50.
    private JournalQuestion Ask()
    {
        var row = Words[random.Next(0, Words.Length - 2) + 1];
        return new JournalQuestion(row.Word, row.Entry, row.Page, Decode(row.Length, row.Chars));
    }

    // copyprot.pas:37-50 Decode: each letter is the byte plus 40 plus the word's length, as a Byte.
    internal static string Decode(byte length, byte[] chars)
    {
        var letters = new char[length];
        for (var index = 0; index < length; index++)
        {
            letters[index] = (char)unchecked((byte)(chars[index] + CipherBias + length));
        }
        return new string(letters);
    }
}
