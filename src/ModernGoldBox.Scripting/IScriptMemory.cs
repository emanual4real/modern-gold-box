using ModernGoldBox.Formats;

namespace ModernGoldBox.Scripting;

/// <summary>The addresses a script reads and writes. Each game maps its own.</summary>
public interface IScriptMemory
{
    /// <summary>The value at an address; the operand kind says whether it is a byte or a word.</summary>
    ushort Read(ushort address, EclOperandKind kind);

    void Write(ushort address, ushort value, EclOperandKind kind);

    string ReadString(ushort address);

    void WriteString(ushort address, string text);
}
