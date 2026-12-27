using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// The rule-book check tables of gdconsts.pas:155-235 and the decoding of
/// camp.pas:104-128 RuleBookCheck.DecodeAnswer.
/// </summary>
public static class RuleBookTable
{
    // gdconsts.pas:156-164 headLetterTable[1..204].
    private static readonly sbyte[] HeadingLetterDeltas =
    [
        -9, -4, 2, 0, -3, -14, 3, -15, 2, -9, -3, -4, -19, -16, -15, -6, -3, -16, -53, 4, -6, 0, -53, -5, -9, -20, 4, -22,
        -24, -9, -9, -20, -15, -22, -61, -10, -9, -28, -11, -9, -24, -25, -61, -12, -8, -20, -26, -18, -17, -4, 4, 2, -8,
        -3, -10, -49, -4, -12, -3, 4, 2, -21, -18, -16, -14, -9, -9, -14, -9, -16, -55, -3, -8, -55, -7, -11, -22, 2, -2,
        -15, -19, -1, -15, -10, -17, -56, -21, -16, -23, -6, -23, -21, -4, -19, -6, -5, -19, -14, -21, -4, -21, -19, -2,
        -17, -4, -54, -3, -2, -21, -2, -1, -3, 2, -10, -4, -2, -8, 7, 4, -7, 0, 0, 7, -15, -9, 4, -9, -6, -9, 8, -17, 2, -9,
        -3, -4, -11, -2, -13, -1, 5, -2, 4, -11, 2, 3, -9, 3, 1, -10, -11, 8, -19, -18, -11, -8, -11, 0, 5, -52, -1, -17,
        -5, -2, -15, -1, -14, -3, -6, -8, -1, -2, -10, -1, 5, -9, 3, 1, -10, -11, 8, 2, -10, -4, -2, -8, -9, -4, -8, 7, -4,
        -8, 6, 7, 4, -7, 0, 0, 7, -9, -4, -11, 6, 8, 7,
    ];

    // gdconsts.pas:166-173 wordLetterTable[1..188].
    private static readonly sbyte[] WordLetterDeltas =
    [
        1, -8, -8, -5, -11, -5, -13, -2, 15, 5, 11, 8, 0, 2, -1, 4, -11, -13, 4, -7, -1, -2, -6, -9, 10, -9, 2, 5, -9, -6,
        -8, 3, 3, -8, 3, 3, -9, -6, -4, -2, 3, 2, 5, -9, -6, 7, -9, 6, -7, -7, 2, 5, 1, -9, 15, -12, -7, -14, 3, -14, -12,
        5, -10, 3, 12, 7, -11, -9, 8, -3, 10, -7, 2, 3, 7, -4, 2, 1, 6, 14, -1, 6, 10, -2, -5, 3, -6, -8, 5, 3, -9, 4, 15,
        -3, 6, 9, -3, 6, 9, 13, -2, -5, 4, 4, 6, -7, 9, 1, 6, -11, -9, 8, -3, 10, -7, -6, 11, -6, 7, 14, -12, -11, -4, -1,
        -4, 7, 12, 1, -2, 11, -6, 8, -6, 17, 5, 1, -10, -8, -6, 6, -13, -11, 6, -5, -11, -13, -2, 0, 7, 14, 3, 3, -10, -1,
        -8, 5, -4, -10, 6, -6, -9, 15, 9, 11, -3, 7, -8, 3, 1, -9, 1, -6, 8, 8, 7, -2, 8, 5, -6, 1, 1, -1, -4, 6, 7, -4, 1,
        -6,
    ];

    // gdconsts.pas:175-194 headEntries[1..19].
    private static readonly (byte Letters, byte FirstLetter)[] HeadingEntries =
    [
        (12, 0), (15, 12), (23, 27), (11, 50), (17, 61), (18, 78), (16, 96),
        (5, 112), (6, 117), (12, 123), (10, 135), (6, 145), (14, 151),
        (9, 165), (6, 174), (5, 180), (7, 185), (6, 192), (6, 198),
    ];

    // gdconsts.pas:196-235 wordEntries[1..39].
    private static readonly (byte Word, byte Page, byte Heading, byte Letters, byte FirstLetter)[]
        WordEntries =
        [
            (4, 1, 1, 8, 0), (7, 1, 2, 4, 8), (5, 1, 2, 10, 12),
            (6, 1, 3, 4, 22), (9, 1, 3, 4, 26), (1, 1, 4, 3, 30),
            (1, 1, 4, 3, 33), (2, 2, 5, 5, 36), (8, 2, 5, 4, 41),
            (7, 4, 6, 6, 45), (1, 4, 7, 4, 51), (6, 4, 7, 9, 55),
            (1, 7, 8, 2, 64), (8, 7, 8, 6, 66), (6, 7, 8, 7, 72),
            (5, 8, 9, 3, 79), (8, 8, 9, 4, 82), (6, 8, 9, 3, 86),
            (3, 8, 10, 4, 89), (6, 8, 10, 3, 93), (6, 8, 10, 3, 96),
            (1, 9, 11, 4, 99), (8, 9, 11, 4, 103), (1, 10, 12, 2, 107),
            (7, 10, 12, 6, 109), (1, 5, 13, 5, 115), (8, 5, 13, 7, 120),
            (7, 10, 14, 5, 127), (8, 10, 14, 2, 132), (6, 12, 15, 5, 134),
            (9, 12, 15, 8, 139), (7, 15, 16, 5, 147), (9, 15, 16, 7, 152),
            (4, 17, 17, 4, 159), (8, 17, 17, 6, 163), (5, 49, 18, 5, 169),
            (9, 49, 18, 2, 174), (1, 53, 19, 5, 176), (7, 53, 19, 7, 181),
        ];

    /// <summary>The highest question index camp.pas:144 can pick.</summary>
    public const int ReachableQuestionCount = 25;

    // camp.pas:144: wordIndex := Random(25) + 1.
    // SOURCE DEFECT: camp.pas:144 Random(25) + 1 never reaches the gdconsts.pas:222-235 journal questions 26-39, so the journal label of
    // camp.pas:160-162 is never shown.
    public static RuleBookQuestion Choose(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return GetQuestion(random.Next(1, ReachableQuestionCount));
    }

    public static int QuestionCount => WordEntries.Length;

    public static int HeadingCount => HeadingEntries.Length;

    /// <summary>Decodes question <paramref name="wordIndex"/> (1-39).</summary>
    public static RuleBookQuestion GetQuestion(int wordIndex)
    {
        if (wordIndex < 1 || wordIndex > WordEntries.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wordIndex),
                "Rule-book question indexes run from 1 through 39.");
        }

        var entry = WordEntries[wordIndex - 1];
        return new(
            entry.Word,
            entry.Page,
            GetHeading(entry.Heading),
            Decode(WordLetterDeltas, entry.Letters, entry.FirstLetter),
            // camp.pas:157: wordIndex <= 25 says "rule book".
            Journal: wordIndex > ReachableQuestionCount);
    }

    /// <summary>Decodes heading <paramref name="headingIndex"/> (1-19).</summary>
    public static string GetHeading(int headingIndex)
    {
        if (headingIndex < 1 || headingIndex > HeadingEntries.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(headingIndex),
                "Rule-book heading indexes run from 1 through 19.");
        }

        var entry = HeadingEntries[headingIndex - 1];
        return Decode(HeadingLetterDeltas, entry.Letters, entry.FirstLetter);
    }

    // camp.pas:110-124: letter N (1-based) is table[firstLetter + N]
    // + 70 + count. The C# arrays are 0-based, so index firstLetter + N - 1.
    private static string Decode(
        sbyte[] deltas,
        byte letters,
        byte firstLetter)
    {
        Span<char> text = stackalloc char[letters];
        for (var letter = 0; letter < letters; letter++)
        {
            text[letter] = (char)(deltas[firstLetter + letter] + 70 + letters);
        }

        return new string(text);
    }
}
