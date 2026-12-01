namespace ChampionsOfKrynn.Formats.Scripting;

public enum EclOperandKind : byte
{
    ByteLiteral = 0,
    WordAddress = 1,
    WordLiteral = 2,
    ByteAddress = 3,
    InlineString = 0x80,
    StringAddress = 0x81,
}
