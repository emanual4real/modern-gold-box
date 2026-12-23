namespace Krynn.Core.Characters;

/// <summary>
/// Class ids in the classNames order: single classes 0 to 7 (which index the class level arrays), then the multi-classes
/// 8 to 16 (c_class.pas is identical in CoK and DKK). Knight is a Krynn class.
/// </summary>
public enum CharacterClass : byte
{
    Cleric = 0,
    Druid = 1,
    Fighter = 2,
    Paladin = 3,
    Ranger = 4,
    Mage = 5,
    Thief = 6,
    Knight = 7,
    ClericFighter = 8,
    ClericFighterMage = 9,
    ClericRanger = 10,
    ClericMage = 11,
    ClericThief = 12,
    FighterMage = 13,
    FighterThief = 14,
    FighterMageThief = 15,
    MageThief = 16,
}
