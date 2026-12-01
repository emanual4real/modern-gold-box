namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterIdentity
{
    public CharacterIdentity(
        CharacterId id,
        string name,
        Race race,
        CharacterClass characterClass,
        sbyte gender,
        sbyte alignment)
    {
        Name = ValidateName(name);
        Id = id;
        Race = race;
        CharacterClass = characterClass;
        Gender = gender;
        Alignment = alignment;
    }

    public CharacterId Id { get; }
    public string Name { get; private set; }
    public Race Race { get; }
    public CharacterClass CharacterClass { get; }
    public sbyte Gender { get; }
    public sbyte Alignment { get; }

    public void Rename(string name) => Name = ValidateName(name);

    private static string ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Length > 15)
        {
            throw new ArgumentException("A character name cannot exceed 15 characters.", nameof(name));
        }

        return name;
    }
}
