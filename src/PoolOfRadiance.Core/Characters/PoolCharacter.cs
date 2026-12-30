using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;

namespace PoolOfRadiance.Core.Characters;

/// <summary>
/// A Pool of Radiance character (POOLVARS.PAS, TCharacter), changed in place as the game changes it. It holds what
/// creation, the class statistics and the item list use; icon and combat fields are added with their systems.
/// </summary>
public sealed partial class PoolCharacter : ICharacterPart<PoolCharacter>, IPartyMember
{
    public const int ClassCount = 8;
    public const int SpellCount = 0x38;
    public const int SpellLevels = 3;
    public const int SavingThrowCount = 5;
    public const int ThiefSkillCount = 8;

    public string Name { get; set; } = "";

    /// <summary>A random byte that tells two characters of one name apart (OVL16.PAS:AddSavedCharacters).</summary>
    public byte RandomTag { get; set; }

    /// <summary>
    /// +$84: from <c>0x80</c> the computer runs the member, a non-player character, and the low bits are its morale;
    /// 0 for a player's character.
    /// </summary>
    public byte Npc { get; set; }

    /// <summary>+$85: the treasure shares a non-player character takes after a fight.</summary>
    public byte HirelingShare { get; set; }

    public bool IsNonPlayer => Npc >= PartyAdditionRules.NonPlayer;

    /// <summary>The player has handed the character to the computer in fights (+$10F).</summary>
    public bool QuickFight { get; set; }

    public Race Race { get; set; }

    public Sex Sex { get; set; }

    public ClassCombination Classes { get; set; }

    public Alignment Alignment { get; set; }

    public int Age { get; set; }

    /// <summary>+$10..+$15, indexed by <see cref="Ability"/>.</summary>
    public byte[] Abilities { get; private set; } = new byte[6];

    /// <summary>The percentile of an 18 strength (+$16).</summary>
    public byte ExceptionalStrength { get; set; }

    /// <summary>+$96, indexed by <see cref="CharacterClass"/>.</summary>
    public byte[] ClassLevels { get; private set; } = new byte[ClassCount];

    public byte HighestLevel { get; set; }

    /// <summary>The experience points (+$AC).</summary>
    public int Experience { get; set; }

    public byte MaximumHitPoints { get; set; }

    public byte CurrentHitPoints { get; set; }

    /// <summary>The hit points rolled, without the constitution adjustment, shared over the classes (+$B1).</summary>
    public byte RolledHitPoints { get; set; }

    /// <summary>+$88, indexed by <see cref="CoinKind"/>.</summary>
    public ushort[] Coins { get; private set; } = new ushort[7];

    /// <summary>60 less the THAC0 (+$2D).</summary>
    public byte ToHit { get; set; }

    /// <summary>60 less the unarmored armor class.</summary>
    public byte BaseArmorClass { get; set; }

    public byte Attacks { get; set; }

    public byte BaseDamageSides { get; set; }

    public byte Movement { get; set; }

    /// <summary>
    /// What the readied items and the abilities make of the character. Not saved: <c>PoolCombatValues.Recalculate</c>
    /// works it out.
    /// </summary>
    public PoolCombat Combat { get; private set; } = new();

    public byte CombatSize { get; set; }

    /// <summary>The item classes the character can use, one bit per class.</summary>
    public byte ItemBits { get; set; }

    /// <summary>The bits an item's class mask is tested against.</summary>
    // DECIDED (user, 2026-12-27): the added ranger. ITEMS allows its bit (POOLVARS.PAS:939) nothing, the original having
    // no rangers, so a ranger also uses what a fighter does.
    public byte UsableItemBits => Level(CharacterClass.Ranger) > 0
        ? (byte)(ItemBits | ClassTables.ItemBits[(int)CharacterClass.Fighter])
        : ItemBits;

    /// <summary>1 for the small combat figure, 2 for the large one.</summary>
    public byte IconSize { get; set; }

    /// <summary>+$BD: the CHEAD picture of the combat icon, 0 to 13.</summary>
    public byte IconHead { get; set; }

    /// <summary>+$BE: the CBODY picture of the combat icon (the weapon), 0 to 31.</summary>
    public byte IconBody { get; set; }

    /// <summary>+$C1: the icon's color pairs: body, arm, leg, hair and face, shield, weapon.</summary>
    public byte[] IconColors { get; private set; } = DefaultIconColors.Create();

    /// <summary>+$BB: the head of the sheet's portrait, from 1; 0 for none.</summary>
    public byte Head { get; set; }

    /// <summary>+$BC: the body of the portrait, from 1; 0 for none.</summary>
    public byte Body { get; set; }

    /// <summary>+$6D: paralysis and poison, petrification, rod, breath, spell.</summary>
    public byte[] SavingThrows { get; private set; } = new byte[SavingThrowCount];

    /// <summary>+$77: pick pockets, locks, traps, move silently, hide, hear noise, climb, read languages.</summary>
    public byte[] ThiefSkills { get; private set; } = new byte[ThiefSkillCount];

    /// <summary>Spells a day, [0 cleric or 1 magic-user][spell level 1..3 less one].</summary>
    public byte[][] SpellSlots { get; private set; } = [new byte[SpellLevels], new byte[SpellLevels]];

    /// <summary>+$33: indexed by spell number 1..56; entry 0 is unused.</summary>
    public bool[] KnownSpells { get; private set; } = new bool[SpellCount + 1];

    public List<Effect> Effects { get; private set; } = [];

    internal void ReplaceEffects(IReadOnlyList<Effect> effects) => Effects = [.. effects];

    /// <summary>The carried items in the order of the game's list (+$C8).</summary>
    public List<Item> Items { get; private set; } = [];

    /// <summary>
    /// The minutes until a paladin may lay on hands again. A field and not the Krynn games' effect 109, which in this game
    /// is immunity to Hold.
    /// </summary>
    public ushort LayOnHandsWait { get; set; }

    /// <summary>
    /// The minutes until each cure disease a paladin has used comes back. Not the Krynn games' effect 110, which is not
    /// one of this game's affects.
    /// </summary>
    public List<ushort> CureWaits { get; set; } = [];

    /// <summary>+$74: the levels monsters have drained.</summary>
    public byte DrainedLevels { get; set; }

    /// <summary>+$75: the hit points that went with them.</summary>
    public byte LostHitPoints { get; set; }

    bool IPartyMember.InPlay => Status is CreatureStatus.Okay or CreatureStatus.Animated;

    // DECIDED (user, 2026-12-30): a name with a level to gain is light magenta, as in the Krynn games. RES12.PAS:1062-1076,
    // DrawCharacterName, only light red, yellow and light cyan.
    bool IPartyMember.ReadyToTrain => PoolTraining.IsReadyToTrain(this);

    // RES12.PAS:1062-1076, DrawCharacterName: a creature on the monsters' side is yellow.
    bool IPartyMember.IsOpponent => Side == 1;

    int IPartyMember.CurrentHitPoints => CurrentHitPoints;

    int IPartyMember.MaximumHitPoints => MaximumHitPoints;

    int IPartyMember.ArmorClass => 60 - Combat.ArmorClass;

    public byte Level(CharacterClass which) => ClassLevels[(int)which];

    public byte Score(Ability ability) => Abilities[(int)ability];

    public PoolCharacter Clone()
    {
        var copy = (PoolCharacter)MemberwiseClone();
        copy.Combat = Combat.Clone();
        copy.Abilities = [.. Abilities];
        copy.ClassLevels = [.. ClassLevels];
        copy.Coins = [.. Coins];
        copy.SavingThrows = [.. SavingThrows];
        copy.ThiefSkills = [.. ThiefSkills];
        copy.SpellSlots = [[.. SpellSlots[0]], [.. SpellSlots[1]]];
        copy.KnownSpells = [.. KnownSpells];
        copy.MemorizedSpells = [.. MemorizedSpells];
        copy.CureWaits = [.. CureWaits];
        copy.Effects = [.. Effects.Select(effect => effect.Clone())];
        copy.Items = [.. Items.Select(item => item.Clone())];
        return copy;
    }
}
