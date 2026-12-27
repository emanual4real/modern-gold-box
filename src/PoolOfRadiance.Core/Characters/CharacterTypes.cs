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

/// <summary>
/// The effects creation gives a character (OVL16.PAS, the Affect constants of CreateCharacter). The numbers are Pool
/// of Radiance's own; how they map to <see cref="ModernGoldBox.Core.Magic.EffectKind"/> is settled when effects are ported.
/// </summary>
public enum RaceEffect : byte
{
    BonusVsKoboldGoblin = 0x12,
    BonusVsOrcGoblin = 0x1A,
    GiantsAttackPenalty = 0x2F,
    GnollBugbearAttackPenalty = 0x30,
    PoisonSaveConstitutionBonus = 0x5A,
    SaveConstitutionBonus = 0x61,
    ElfCharmSleepResistance = 0x6B,
    HalfElfCharmSleepResistance = 0x7C
}
