using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>
/// The questions of camp.pas:98-165 RuleBookCheck (DKK): the table gdconsts.pas:177-212 copyProtectionData (five rows of 82 bytes, which
/// camp.pas:22-36 views as TEncodedRow). One random word of one random heading; each letter is stored as its code less 40 less the length
/// of the word. <see cref="CopyProtectionSession{TQuestion}"/> asks it.
/// </summary>
public static class RuleBookTable
{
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

    // camp.pas:139-140 chooses the heading and the word; 146-153: the word number is metaWords[wordIndex].wordNo (the record that starts
    // the row), the page is data[21].
    // SOURCE DEFECT: camp.pas:148-151 read metaWords and words as arrays [0..4] with an index of 1..5, so an index of 5 reads one record past
    // the last; it stays inside the 82-byte row, so the read is kept as it is.
    public static RuleBookQuestion Choose(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var headingIndex = random.Next(0, 4) + 1;
        var wordIndex = random.Next(0, 4) + 1;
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
