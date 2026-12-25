using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PostCombatLootCollectorTests
{
    [Fact]
    public void CollectsDefeatedEnemyMoneyAndPrependsItemCopies()
    {
        // DetermineLootExp, postcbt.pas:58-105, prepends each hostile item.
        var first = CreateEnemy(1, CreatureStatus.Dead);
        first.Money = Money.Empty with { Silver = 100, Steel = 2 };
        first.AddItem(CreateItem(1, "First"));
        first.AddItem(CreateItem(2, "Second"));
        var second = CreateEnemy(2, CreatureStatus.Unconscious);
        second.Money = Money.Empty with { Copper = 20 };
        second.AddItem(CreateItem(3, "Third"));
        var survivor = CreateEnemy(3, CreatureStatus.Running);
        survivor.Money = Money.Empty with { Jewelry = 999 };

        var loot = PostCombatLootCollector.Collect(
        [
            Combatant(first, isPartyMember: false),
            Combatant(second, isPartyMember: false),
            Combatant(survivor, isPartyMember: false),
        ]);

        Assert.Equal(100, loot.Money.Silver);
        Assert.Equal(20, loot.Money.Copper);
        Assert.Equal(2, loot.Money.Steel);
        Assert.Equal(
            ["Third", "Second", "First"],
            loot.Items.Select(item => item.Name));
        Assert.DoesNotContain(loot.Items, item => item.Equipped);
        Assert.NotSame(first.Inventory[0], loot.Items[^1]);
    }

    [Fact]
    public void SuppressesItemsButKeepsMoneyAndExcludesHostilePartyCoins()
    {
        // noCombatItems suppresses the item loop, postcbt.pas:72-90.
        var monster = CreateEnemy(1, CreatureStatus.Dead);
        monster.Money = Money.Empty with { Platinum = 3 };
        monster.AddItem(CreateItem(1, "Monster item"));
        var hostilePartyMember = CreateEnemy(
            2,
            CreatureStatus.Dead,
            isHostile: true);
        hostilePartyMember.Money =
            Money.Empty with { Gems = 4 };
        hostilePartyMember.AddItem(CreateItem(2, "Stolen item"));

        var loot = PostCombatLootCollector.Collect(
        [
            Combatant(monster, isPartyMember: false),
            Combatant(hostilePartyMember, isPartyMember: true),
        ], suppressItems: true);

        Assert.Equal(3, loot.Money.Platinum);
        Assert.Equal(0, loot.Money.Gems);
        Assert.Empty(loot.Items);
    }

    [Fact]
    public void NonVictoryDoesNotCreateLoot()
    {
        var monster = CreateEnemy(1, CreatureStatus.Dead);
        monster.Money = Money.Empty with { Platinum = 3 };
        monster.AddItem(CreateItem(1, "Loot"));
        var resolution = new PostCombatResolution(
            CombatOutcome.Continuing,
            false,
            false,
            new Dictionary<CharacterId, IReadOnlyList<EffectId>>(),
            []);

        var loot = PostCombatLootCollector.CollectFor(
            resolution,
            [Combatant(monster, isPartyMember: false)]);

        Assert.Equal(Money.Empty, loot.Money);
        Assert.Empty(loot.Items);
    }

    private static CombatantState Combatant(
        Character character,
        bool isPartyMember) =>
        new(
            character,
            CombatSide.Enemy,
            new(1, 1),
            isPartyMember);

    private static Character CreateEnemy(
        int id,
        CreatureStatus status,
        bool isHostile = false)
    {
        var character = new Character(
            new(
                new(id),
                $"Enemy {id}",
                Race.Monster,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = status,
        };
        character.Runtime.Hostile = (sbyte)(isHostile ? 1 : 0);
        return character;
    }

    private static Item CreateItem(int id, string name) =>
        new(
            new(id),
            name,
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
}
