using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiEquipmentServiceTests
{
    [Fact]
    public void SelectsRangedWeaponAndBestShieldFromSourceThresholds()
    {
        var catalog = Catalog();
        var combatant = Combatant();
        combatant.Character.Runtime.SetUnarmedProfile(
            0,
            2,
            6,
            0);
        var melee = Item(1, 1, plus: 0);
        var ranged = Item(2, 2, plus: 0);
        var shield = Item(3, 3, plus: 2);
        combatant.Character.AddItem(melee);
        combatant.Character.AddItem(ranged);
        combatant.Character.AddItem(shield);

        var result =
            new CombatAiEquipmentService(catalog).Apply(
                combatant,
                adjacentEnemy: false,
                targetIsUndead: false);

        Assert.Same(ranged, result.Weapon);
        Assert.Same(shield, result.Shield);
        Assert.True(result.Changed);
        Assert.True(ranged.Equipped);
        Assert.True(shield.Equipped);
        Assert.False(melee.Equipped);
    }

    [Fact]
    public void CursedReadiedWeaponIsNeverSwapped()
    {
        var catalog = Catalog();
        var combatant = Combatant();
        var cursed = Item(1, 1, plus: 0, cursed: true);
        var better = Item(2, 2, plus: 4);
        cursed.Equipped = true;
        combatant.Character.AddItem(cursed);
        combatant.Character.AddItem(better);
        new EquipmentRecalculationService(catalog)
            .Recalculate(combatant.Character);

        var result =
            new CombatAiEquipmentService(catalog).Apply(
                combatant,
                adjacentEnemy: false,
                targetIsUndead: false);

        Assert.Same(cursed, result.Weapon);
        Assert.False(better.Equipped);
    }

    [Fact]
    public void TwoHandedPickIsReadiedAndTheShieldShed()
    {
        // combatai.pas:861-865: the uncursed shield's hands stop counting,
        // so ToggleReadyItem's hand check (viewchar.pas:632-633) lets the
        // two-handed pick on; RecalcStats (line 869) counts 3 hands and
        // lines 876-882 unready the shield.
        var catalog = Catalog();
        var combatant = Combatant();
        var sword = Item(1, 1, plus: 0);
        var greatsword = Item(2, 4, plus: 0);
        var shield = Item(3, 3, plus: 0);
        sword.Equipped = true;
        shield.Equipped = true;
        combatant.Character.AddItem(sword);
        combatant.Character.AddItem(greatsword);
        combatant.Character.AddItem(shield);
        new EquipmentRecalculationService(catalog)
            .Recalculate(combatant.Character);

        var result = new CombatAiEquipmentService(catalog).Apply(
            combatant,
            adjacentEnemy: true,
            targetIsUndead: false);

        Assert.Same(greatsword, result.Weapon);
        Assert.Null(result.Shield);
        Assert.False(sword.Equipped);
        Assert.False(shield.Equipped);
        Assert.Equal(2, combatant.Character.Runtime.HandsEquipped);
        Assert.True(result.Changed);
    }

    [Fact]
    public void HoopakPickIsRefusedForNonKender()
    {
        // combatai.pas:865 readies the pick through ToggleReadyItem, which
        // refuses a hoopak to a non-kender (viewchar.pas:645-647, err 5);
        // the weapon slot stays empty.
        var catalog = Catalog();
        var combatant = Combatant();
        var hoopak = Item(1, KnownItemTypes.Hoopak.Value, plus: 0);
        combatant.Character.AddItem(hoopak);

        var result = new CombatAiEquipmentService(catalog).Apply(
            combatant,
            adjacentEnemy: true,
            targetIsUndead: false);

        Assert.False(hoopak.Equipped);
        Assert.Null(result.Weapon);
        Assert.True(result.Changed);
    }

    [Fact]
    public void OverHandedCursedPairKeepsTheCursedWeapon()
    {
        // combatai.pas:876-880: with a cursed shield the pick is toggled,
        // not equipped[0]; here the pick is the readied cursed two-hander,
        // and ToggleReadyItem keeps a cursed item on (viewchar.pas:623-624).
        var catalog = Catalog();
        var combatant = Combatant();
        var greatsword = Item(1, 4, plus: 0, cursed: true);
        var shield = Item(2, 3, plus: 0, cursed: true);
        greatsword.Equipped = true;
        shield.Equipped = true;
        combatant.Character.AddItem(greatsword);
        combatant.Character.AddItem(shield);
        new EquipmentRecalculationService(catalog)
            .Recalculate(combatant.Character);

        var result = new CombatAiEquipmentService(catalog).Apply(
            combatant,
            adjacentEnemy: true,
            targetIsUndead: false);

        Assert.True(greatsword.Equipped);
        Assert.True(shield.Equipped);
        Assert.Same(greatsword, result.Weapon);
        Assert.True(result.Changed);
    }

    [Fact]
    public void NothingReadiedStillCountsAsAChange()
    {
        // combatai.pas:852-855: with equipped[0] nil weaponNeedsSwap stays
        // True, so equipmentChanged is set even with nothing to ready.
        var catalog = Catalog();
        var combatant = Combatant();

        var result = new CombatAiEquipmentService(catalog).Apply(
            combatant,
            adjacentEnemy: true,
            targetIsUndead: false);

        Assert.Null(result.Weapon);
        Assert.True(result.Changed);
    }

    [Fact]
    public void CoordinatorAppliesCatalogSelectionAndRefreshesWeaponProfile()
    {
        var catalog = Catalog();
        var combatant = Combatant();
        combatant.Character.Runtime.SetUnarmedProfile(
            0,
            2,
            6,
            0);
        var melee = Item(1, 1, plus: 0);
        var ranged = Item(2, 2, plus: 0);
        combatant.Character.AddItem(melee);
        combatant.Character.AddItem(ranged);
        var target = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(2),
                    "Target",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            CombatSide.Enemy,
            new(20, 20),
            false);
        var session = new CombatSession(
            [combatant, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        var weapons = CombatWeaponCatalog.FromBaseItems(
            catalog,
            [new ItemTypeId(1), new ItemTypeId(2)],
            new CombatWeaponProfile(
                2,
                1,
                4,
                0,
                false,
                1,
                false));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)),
            baseItems: catalog,
            weapons: weapons);

        coordinator.Run(session, new(MaximumRounds: 1));

        Assert.Same(ranged, combatant.Character.Runtime.Equipped[0]);
        Assert.NotNull(combatant.PrimaryWeapon);
        Assert.Equal(5, combatant.PrimaryWeapon.Range);
        Assert.True(combatant.PrimaryWeapon.Ranged);
    }

    private static CombatantState Combatant()
    {
        var combatant = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(1),
                    "AI",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            CombatSide.Player,
            new(1, 1),
            true);
        combatant.Character.Runtime.ClassMask = 0xff;
        return combatant;
    }

    private static BaseItemCatalog Catalog() =>
        new(
        [
            new(
                new(1),
                Definition(
                    slot: 0,
                    hands: 1,
                    rolls: 2,
                    dice: 5,
                    rateOfFire: 1,
                    range: 0,
                    properties: 0)),
            new(
                new(2),
                Definition(
                    slot: 0,
                    hands: 1,
                    rolls: 1,
                    dice: 6,
                    rateOfFire: 3,
                    range: 5,
                    properties: 0x1c)),
            new(
                new(3),
                Definition(
                    slot: 1,
                    hands: 1,
                    rolls: 0,
                    dice: 0,
                    rateOfFire: 0,
                    range: 0,
                    properties: 0)),
            new(
                new(4),
                Definition(
                    slot: 0,
                    hands: 2,
                    rolls: 3,
                    dice: 6,
                    rateOfFire: 1,
                    range: 0,
                    properties: 0)),
            new(
                KnownItemTypes.Hoopak,
                Definition(
                    slot: 0,
                    hands: 2,
                    rolls: 3,
                    dice: 6,
                    rateOfFire: 1,
                    range: 0,
                    properties: 0)),
        ]);

    private static BaseItemDefinition Definition(
        byte slot,
        byte hands,
        byte rolls,
        byte dice,
        byte rateOfFire,
        byte range,
        byte properties) =>
        new(
            slot,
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
            0,
            range,
            0xff,
            properties);

    private static Item Item(
        int id,
        int type,
        sbyte plus,
        bool cursed = false) =>
        new(
            new(id),
            $"Item {id}",
            new((byte)type),
            new StandardItemData(0, 0, 0))
        {
            Plus = plus,
            Cursed = cursed,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;

        public int GetBlockingLevel(CombatPosition position) => 0;

        public int GetClearance(CombatPosition position) => 1;

        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
