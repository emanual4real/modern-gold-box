namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterIdentity
{
    private byte knightOrder;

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
    public byte KnightOrder
    {
        get => knightOrder;
        init => knightOrder = value;
    }
    public sbyte Deity { get; set; }
    public byte RobeOrder { get; init; }
    public ushort Age { get; set; }
    public byte Npc { get; private set; }
    public byte CreatureId { get; init; }
    public byte CharacterType { get; init; }

    public void Rename(string name) => Name = ValidateName(name);

    internal void AdvanceKnightOrder() => knightOrder++;

    internal void SetKnightOrder(byte value) => knightOrder = value;

    public void SetNpc(byte value) => Npc = value;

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
