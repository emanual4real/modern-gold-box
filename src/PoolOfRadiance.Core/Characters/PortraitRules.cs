namespace PoolOfRadiance.Core.Characters;

/// <summary>The head and body pictures of the sheet (OVL16.PAS:1510-1551; the block numbers at DS:286F and DS:287D).</summary>
public static class PortraitRules
{
    // SOURCE DEFECT: OVL16.PAS:1512, MaxHeadBank is $E but the table at POOLVARS.PAS:1649 ends at 13, so head 14 reads
    // the byte after it, $44 (the first of the body table), a picture HEAD3 has. C# needs the 15th entry written out.
    private static readonly byte[] Heads = [31, 0, 8, 9, 13, 16, 18, 22, 34, 45, 51, 53, 57, 67, 68];
    private static readonly byte[] Bodies = [68, 1, 2, 3, 4, 7, 8, 18, 24, 26, 33, 35, 37];

    public static int HeadCount => Heads.Length - 1;

    public static int BodyCount => Bodies.Length - 1;

    /// <summary>The HEAD block of a character's head, 1 to <see cref="HeadCount"/>.</summary>
    public static byte HeadBlock(byte head) => Heads[head];

    /// <summary>The BODY block of a character's body, 1 to <see cref="BodyCount"/>.</summary>
    public static byte BodyBlock(byte body) => Bodies[body];

    public static void NextHead(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Head = (byte)(character.Head < HeadCount ? character.Head + 1 : 1);
    }

    public static void NextBody(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Body = (byte)(character.Body < BodyCount ? character.Body + 1 : 1);
    }
}
