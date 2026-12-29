using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ChampionsEquipmentServicesTests
{
    [Fact]
    public void CalculatesBasePlusModifierRateAndHandBonuses()
    {
        // combatai.pas:712-734.
        var character = CreateCharacter();
        var item = Weapon(
            plus: 2,
            special: 0,
            effect: 0);
        var definition = Definition(
            hands: 1,
            rolls: 3,
            dice: 4,
            modifier: 2,
            rateOfFire: 3,
            properties: 0x08);

        var priority =
            Score(
                character,
                item,
                definition,
                targetIsUndead: false);

        Assert.Equal(39, priority);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 11)]
    public void HolyWaterUsesEightAgainstUndeadTarget(
        bool targetIsUndead,
        int expected)
    {
        var character = CreateCharacter();
        var item = Weapon(
            plus: 0,
            special: 0,
            effect: 0,
            KnownItemTypes.HolyWaterVial);
        var definition = Definition(
            hands: 1,
            rolls: 1,
            dice: 1,
            modifier: 0,
            rateOfFire: 0,
            properties: 0);

        var priority =
            Score(
                character,
                item,
                definition,
                targetIsUndead);

        Assert.Equal(expected, priority);
    }

    [Theory]
    [InlineData(0x84, 2, false, 0)]
    [InlineData(0, 83, false, 0)]
    [InlineData(0, 0, true, 0)]
    [InlineData(0, 0, false, 12)]
    public void RejectsHandsAlignmentEffectAndCursedWeapons(
        byte special,
        byte effect,
        bool cursed,
        int expected)
    {
        var character = CreateCharacter();
        var item = Weapon(
            plus: 0,
            special,
            effect,
            cursed: cursed);
        var definition = Definition(
            hands: 2,
            rolls: 3,
            dice: 4,
            modifier: 0,
            rateOfFire: 1,
            properties: 0);

        var priority =
            Score(
                character,
                item,
                definition,
                targetIsUndead: false);

        Assert.Equal(expected, priority);
    }

    [Fact]
    public void RejectsWeaponWhenAvailableHandsWouldExceedThree()
    {
        var character = CreateCharacter();
        character.Runtime.HandsEquipped = 2;
        var priority = Score(
            character,
            Weapon(0, 0, 0),
            Definition(2, 3, 4, 0, 1, 0),
            targetIsUndead: false);

        Assert.Equal(0, priority);
    }

    // combatai.pas:839-896: a bow with arrows scores 8 against the dagger's 7, but is not a true ranged weapon, so an enemy
    // beside the creature makes it take the dagger and the shield.
    [Theory]
    [InlineData(0, 2, false)]
    [InlineData(1, 1, true)]
    public void ReadiesTheBowOnlyWithNoEnemyBesideIt(int adjacent, int weaponType, bool shielded)
    {
        var (combatant, catalog) = Armed(Dagger, Bow, Shield, Arrows);
        var counts = 0;
        var attacks = 0;

        ChampionsEquipmentServices.EquipWeaponAndArmor(
            combatant,
            catalog,
            () =>
            {
                counts++;
                return adjacent;
            },
            () => attacks++);

        var equipped = combatant.Character.Runtime.Equipped;
        Assert.Equal(weaponType == 1 ? Dagger : Bow, equipped[0]?.Type);
        Assert.Equal(shielded, equipped[1] is not null);
        Assert.Equal(1, counts);
        Assert.Equal(1, attacks);
    }

    // combatai.pas:839: the enemies are counted only when a ranged weapon could be chosen.
    [Fact]
    public void DoesNotCountEnemiesWithoutARangedWeapon()
    {
        var (combatant, catalog) = Armed(Dagger, Shield);

        ChampionsEquipmentServices.EquipWeaponAndArmor(
            combatant,
            catalog,
            () => throw new InvalidOperationException("counted"),
            () => { });

        Assert.Equal(Dagger, combatant.Character.Runtime.Equipped[0]?.Type);
        Assert.Equal(Shield, combatant.Character.Runtime.Equipped[1]?.Type);
    }

    private static readonly ItemTypeId Dagger = new(1);
    private static readonly ItemTypeId Bow = new(2);
    private static readonly ItemTypeId Shield = new(3);
    private static readonly ItemTypeId Arrows = new(30);

    private static (CombatantState, BaseItemCatalog) Armed(params ItemTypeId[] types)
    {
        var catalog = new BaseItemCatalog(new Dictionary<ItemTypeId, BaseItemDefinition>
        {
            [Dagger] = Definition(1, 1, 4, 0, 0, 0),
            [Bow] = Definition(2, 1, 6, 0, 2, 0x09) with { Range = 9 },
            [Shield] = Definition(1, 0, 0, 0, 0, 0) with { Slot = 1 },
            [Arrows] = Definition(0, 0, 0, 0, 0, 0) with { Slot = 8 },
        });
        var character = CreateCharacter();
        character.Runtime.ClassMask = 0xff;
        character.Runtime.SetUnarmedProfile(0, 1, 2, 0);
        var id = 0;
        foreach (var type in types)
        {
            var item = new Item(new(++id), "Item", type, new StandardItemData(0, 0, 0));
            character.AddItem(item);
            if (type == Arrows)
            {
                item.Equipped = true;
                character.Runtime.SetEquipped(11, item);
            }
        }

        return (new CombatantState(character, CombatSide.Player, new(1, 1), true), catalog);
    }

    private static byte Score(Character character, Item item, BaseItemDefinition definition, bool targetIsUndead)
    {
        var catalog = new BaseItemCatalog(new Dictionary<ItemTypeId, BaseItemDefinition> { [item.Type] = definition });
        return WeaponAndArmorRules.WeaponScore(
            ChampionsEquipmentServices.Describe(catalog, item),
            character.Runtime.HandsEquipped,
            unchecked((byte)character.Identity.Alignment),
            targetIsUndead,
            holyWaterType: 54);
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Priority",
                Race.Human,
                CharacterClass.Fighter,
                0,
                1),
            new(),
            new());

    private static BaseItemDefinition Definition(
        byte hands,
        byte rolls,
        byte dice,
        sbyte modifier,
        byte rateOfFire,
        byte properties) =>
        new(
            0,
            hands,
            0,
            0,
            0,
            rateOfFire,
            0,
            0,
            0,
            rolls,
            dice,
            modifier,
            0,
            0xff,
            properties);

    private static Item Weapon(
        sbyte plus,
        byte special,
        byte effect,
        ItemTypeId? type = null,
        bool cursed = false) =>
        new(
            new(1),
            "Weapon",
            type ?? new(1),
            new StandardItemData(
                0,
                effect,
                special))
        {
            Plus = plus,
            Cursed = cursed,
        };
}
