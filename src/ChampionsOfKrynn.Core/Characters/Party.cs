namespace ChampionsOfKrynn.Core.Characters;

public sealed class Party
{
    private readonly List<Character> members = [];

    public Party(IEnumerable<Character>? members = null)
    {
        if (members is not null)
        {
            foreach (var member in members)
            {
                Add(member);
            }
        }
    }

    public IReadOnlyList<Character> Members => members;

    public Character? Current { get; private set; }

    public void Add(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (members.Any(member => member.Identity.Id == character.Identity.Id))
        {
            throw new InvalidOperationException($"Character {character.Identity.Id.Value} is already in the party.");
        }

        members.Add(character);
        Current ??= character;
    }

    public void Select(CharacterId id)
    {
        Current = members.SingleOrDefault(member => member.Identity.Id == id)
            ?? throw new InvalidOperationException($"Character {id.Value} is not in the party.");
    }

    public bool MoveCurrentUp()
    {
        var index = GetCurrentIndex();
        var destination = index == 0 ? members.Count - 1 : index - 1;
        return TryMove(index, destination);
    }

    public bool MoveCurrentDown()
    {
        var index = GetCurrentIndex();
        var destination = index == members.Count - 1 ? 0 : index + 1;
        return TryMove(index, destination);
    }

    public bool RemoveCurrent()
    {
        var index = GetCurrentIndex();
        if (members.Count == 1)
        {
            return false;
        }

        members.RemoveAt(index);
        Current = members[Math.Min(index, members.Count - 1)];
        return true;
    }

    public void Move(int sourceIndex, int destinationIndex)
    {
        if ((uint)sourceIndex >= (uint)members.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceIndex));
        }

        if ((uint)destinationIndex >= (uint)members.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationIndex));
        }

        var member = members[sourceIndex];
        members.RemoveAt(sourceIndex);
        members.Insert(destinationIndex, member);
    }

    private bool TryMove(int sourceIndex, int destinationIndex)
    {
        if (members.Count < 2 || sourceIndex == destinationIndex)
        {
            return false;
        }

        Move(sourceIndex, destinationIndex);
        return true;
    }

    private int GetCurrentIndex()
    {
        if (Current is null)
        {
            throw new InvalidOperationException("The party has no current character.");
        }

        var index = members.IndexOf(Current);
        if (index < 0)
        {
            throw new InvalidOperationException("The current character is not in the party.");
        }

        return index;
    }
}
