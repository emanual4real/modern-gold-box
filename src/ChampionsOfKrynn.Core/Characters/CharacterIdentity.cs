using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterIdentity
{
    private sbyte alignment;
    private byte knightOrder;
    private byte robeOrder;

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
    public sbyte Alignment
    {
        get => alignment;
        init => alignment = value;
    }
    public byte KnightOrder
    {
        get => knightOrder;
        init => knightOrder = value;
    }
    public sbyte Deity { get; set; }
    public byte RobeOrder
    {
        get => robeOrder;
        init => robeOrder = value;
    }
    public ushort Age { get; set; }
    public byte Npc { get; private set; }
    private byte creatureId;
    public byte CreatureId
    {
        get => creatureId;
        init => creatureId = value;
    }

    /// <summary>
    /// saveload.pas:AddCreatureToParty, line 588: a creature added to the
    /// party keeps its monster number as its creature ID.
    /// </summary>
    public void SetCreatureId(byte value) => creatureId = value;
    public byte CharacterType { get; set; }

    public void SetCharacterType(byte characterType) =>
        CharacterType = characterType;

    public void Rename(string name) => Name = ValidateName(name);

    internal void AdvanceKnightOrder() => knightOrder++;

    internal void SetKnightOrder(byte value) => knightOrder = value;

    internal void SetAlignment(sbyte value) => alignment = value;

    internal void SetRobeOrder(byte value) => robeOrder = value;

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
