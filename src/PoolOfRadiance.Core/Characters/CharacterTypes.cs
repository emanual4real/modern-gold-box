namespace PoolOfRadiance.Core.Characters;

/// <summary>The race numbers of the record (POOLVARS.PAS:621-627; 0 is a monster).</summary>
public enum Race : byte
{
    Monster, Dwarf, Elf, Gnome, HalfElf, Halfling, HalfOrc, Human
}

public enum Sex : byte
{
    Male, Female
}

/// <summary>The eight classes a character has a level in (POOLVARS.PAS, ClassNames 0..7).</summary>
public enum CharacterClass : byte
{
    Cleric, Druid, Fighter, Paladin, Ranger, MagicUser, Thief, Monk
}

/// <summary>The class or classes picked at creation (POOLVARS.PAS, ClassNames): 0..7 are the single classes.</summary>
public enum ClassCombination : byte
{
    Cleric, Druid, Fighter, Paladin, Ranger, MagicUser, Thief, Monk,
    ClericFighter, ClericFighterMagicUser, ClericRanger, ClericMagicUser, ClericThief,
    FighterMagicUser, FighterThief, FighterMagicUserThief, MagicUserThief
}

/// <summary>POOLVARS.PAS, AlignmentNames.</summary>
public enum Alignment : byte
{
    LawfulGood, LawfulNeutral, LawfulEvil, NeutralGood, TrueNeutral, NeutralEvil, ChaoticGood, ChaoticNeutral, ChaoticEvil
}

/// <summary>The six scores in the order of the record (+$10..+$15).</summary>
public enum Ability : byte
{
    Strength, Intelligence, Wisdom, Dexterity, Constitution, Charisma
}

/// <summary>The seven kinds of money in the order of the record (+$88).</summary>
public enum CoinKind : byte
{
    Copper, Silver, Electrum, Gold, Platinum, Gems, Jewelry
}
