namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationSearchState
{
    public const byte Searching = 0x01;
    public const byte LookPending = 0x02;

    public byte Flags { get; private set; }
    public bool IsSearching => (Flags & Searching) != 0;
    public bool IsLookPending => (Flags & LookPending) != 0;

    public void ToggleSearch()
    {
        Flags ^= Searching;
    }

    public void BeginLook()
    {
        Flags |= LookPending;
    }

    public void CompleteLook()
    {
        Flags &= unchecked((byte)~LookPending);
    }
}
