using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using static ChampionsOfKrynn.Core.Tests.CombatSessionTestCreatures;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:925-947, the end of MakeAttack for a ranged attack with a
/// damaging item: the stack loses the phase-1 attacks made, and an item at
/// quantity 0 is removed, a throwable one (charhlp.pas:1626-1634) without
/// effect 23 leaving a copy in the treasure. A readied hoopak
/// (charhlp.pas:1617-1624) spends nothing.
/// </summary>
public sealed class CombatThrownWeaponTests
{
    private static readonly CombatWeaponProfile Dagger =
        new(2, 1, 4, Range: 4, Ranged: true, Throwable: true,
            ItemType: new ItemTypeId(3));

    private static readonly CombatWeaponProfile Bow =
        new(4, 1, 6, Range: 21, Ranged: true, ConsumesAmmunition: true,
            ItemType: new ItemTypeId(31));

    // Line 928: Dec(quantity, attacksMade[1]) while above 0.
    [Fact]
    public void StackLosesTheAttacksMade()
    {
        var (session, attacker) = Start(Dagger);
        var darts = Add(attacker, quantity: 5);

        Assert.False(session.SpendRangedItem(attacker, darts, 2));

        Assert.Equal(3, darts.Quantity);
        Assert.Contains(darts, attacker.Character.Inventory);
        Assert.Empty(session.ThrownTreasure);
    }

    // Lines 929-946: the last throwable item becomes treasure, unreadied.
    [Fact]
    public void LastThrowableItemBecomesThrownTreasure()
    {
        var (session, attacker) = Start(Dagger);
        var dagger = Add(attacker, quantity: 2);

        Assert.True(session.SpendRangedItem(attacker, dagger, 2));

        Assert.DoesNotContain(dagger, attacker.Character.Inventory);
        var copy = Assert.Single(session.ThrownTreasure);
        Assert.NotSame(dagger, copy);
        Assert.Equal(dagger.Id, copy.Id);
        Assert.Equal(0, copy.Quantity);
        Assert.False(copy.Equipped);
    }

    // Line 927 skips the decrement at quantity 0; line 929 then uses the
    // single item up.
    [Fact]
    public void SingleItemOfQuantityZeroIsThrownAway()
    {
        var (session, attacker) = Start(Dagger);
        var dagger = Add(attacker, quantity: 0);

        Assert.True(session.SpendRangedItem(attacker, dagger, 1));
        Assert.Single(session.ThrownTreasure);
    }

    // DECIDED (user, 2026-12-26): a thrown Spiritual Hammer comes back; the source (cbtacts.pas:930) removes it.
    [Fact]
    public void AThrownSpiritualHammerStaysReadied()
    {
        var (session, attacker) = Start(Dagger);
        var dagger = Add(attacker, quantity: 1, effect: 23);

        Assert.False(session.SpendRangedItem(attacker, dagger, 1));
        Assert.True(Assert.Single(attacker.Character.Inventory).Equipped);
        Assert.Empty(session.ThrownTreasure);
    }

    // Line 947: arrows fired from a bow (not throwable) are removed.
    [Fact]
    public void LastArrowIsRemovedWithoutTreasure()
    {
        var (session, attacker) = Start(Bow);
        var arrows = Add(attacker, quantity: 1);

        Assert.True(session.SpendRangedItem(attacker, arrows, 1));
        Assert.DoesNotContain(arrows, attacker.Character.Inventory);
        Assert.Empty(session.ThrownTreasure);
    }

    // Line 926: a readied hoopak spends nothing.
    [Fact]
    public void HoopakSpendsNothing()
    {
        var (session, attacker) = Start(Dagger with
        {
            ItemType = KnownItemTypes.Hoopak,
        });
        var stones = Add(attacker, quantity: 1);

        Assert.False(session.SpendRangedItem(attacker, stones, 1));
        Assert.Equal(1, stones.Quantity);
    }

    // SOURCE DEFECT: the Byte Dec has no floor.
    [Fact]
    public void DecrementWrapsAsAByte()
    {
        var (session, attacker) = Start(Dagger);
        var darts = Add(attacker, quantity: 1);

        Assert.False(session.SpendRangedItem(attacker, darts, 2));
        Assert.Equal(255, darts.Quantity);
    }

    [Fact]
    public void CopiesKeepThrowOrderAndReachTheEndResult()
    {
        var (session, attacker) = Start(Dagger);
        var first = Add(attacker, quantity: 0, id: 10);
        var second = Add(attacker, quantity: 0, id: 11);

        session.SpendRangedItem(attacker, first, 1);
        session.SpendRangedItem(attacker, second, 1);
        var end = session.EndAndCleanup(CombatOutcome.PlayerVictory);

        Assert.Equal(
            [new ItemId(10), new ItemId(11)],
            end.ThrownTreasure.Select(item => item.Id));
    }

    [Fact]
    public void RangedAttackReportsTheRemovedItem()
    {
        var (session, attacker) = Start(Dagger);
        var dagger = Add(attacker, quantity: 0);
        var defender = session.Combatants.Single(
            combatant => !ReferenceEquals(combatant, attacker));

        var result = new CombatRangedAttackCommand(
                new CombatAttackCommand(new FixedRandom(1)))
            .Execute(session, attacker, defender, dagger);

        Assert.True(result.ItemRemoved);
        Assert.Equal(0, result.AmmunitionConsumed);
        Assert.Single(session.ThrownTreasure);
    }

    private static (CombatSession, CombatantState) Start(
        CombatWeaponProfile weapon)
    {
        var player = Create(1, CombatSide.Player, new(1, 1));
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = Create(2, CombatSide.Enemy, new(4, 1));
        player.SetPrimaryWeapon(weapon);
        var session = new CombatSession(
            [player, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArenaMap());
        session.Start();
        session.BeginRound();
        return (session, player);
    }

    private static Item Add(
        CombatantState owner,
        byte quantity,
        byte effect = 0,
        int id = 1)
    {
        var item = new Item(
            new(id),
            "Synthetic missile",
            new(3),
            new StandardItemData(0, EffectId.FromChampions(effect).ChampionsNumber, 0))
        {
            Quantity = quantity,
            Equipped = true,
        };
        owner.Character.AddItem(item);
        return item;
    }

    private sealed class OpenArenaMap : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
