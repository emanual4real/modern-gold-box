using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed record CharacterCreationRequest(
    CharacterId Id,
    string Name,
    Race Race,
    CharacterClass CharacterClass,
    sbyte Gender,
    sbyte Deity,
    sbyte Alignment,
    ItemId? KnightEquipmentFirstItemId = null);
