namespace ModernGoldBox.Core.Characters;

/// <summary>The name field of Modify Character: a cursor over the name, 1-based as the source's (CoK chargen.pas:940-1100, DKK 944-1017).</summary>
public sealed record NameEdit(string Name, int Cursor)
{
    public const int Longest = 15;

    /// <summary>chargen.pas:978-985: a character from space to z goes at the cursor; the name grows by a space when the cursor passes its end.</summary>
    public NameEdit Type(char key)
    {
        if (key is < ' ' or > 'z' || Cursor > Longest)
        {
            return this;
        }
        var name = Name.PadRight(Cursor);
        var chars = name.ToCharArray();
        chars[Cursor - 1] = key;
        var cursor = Math.Min(Cursor + 1, Longest);
        var result = new string(chars);
        if (cursor > result.Length)
        {
            result += ' ';
        }
        return new NameEdit(result, cursor);
    }

    /// <summary>chargen.pas:966-977: the character at the cursor is taken out (not the first column), and the cursor stays inside the name.</summary>
    public NameEdit Backspace()
    {
        if (Cursor <= 1 || Cursor > Name.Length)
        {
            return this;
        }
        var name = Name.Remove(Cursor - 2, 1);
        return new NameEdit(name, Cursor > name.Length ? name.Length : Cursor);
    }

    /// <summary>chargen.pas:1000-1017: Delete in a name of two or more characters takes the last one at the end and else the one under the cursor.</summary>
    public NameEdit Delete()
    {
        if (Name.Length <= 1)
        {
            return this;
        }
        if (Cursor == Name.Length)
        {
            return new NameEdit(Name[..^1], Name.Length - 1);
        }
        return Cursor < 1 || Cursor > Name.Length ? this : this with { Name = Name.Remove(Cursor - 1, 1) };
    }
}
