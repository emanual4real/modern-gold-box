using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationShopTests
{
    // The outpost Armoury's shape (ECL1 #17 at $8782): SAVE 1 enterShop,
    // SAVE 16 priceLevel, CLEAR MONSTERS, TREASURE block 16, COMBAT; then a
    // marker so the test can see the script resume.
    private static readonly byte[] ArmouryScript =
    [
        0x09, 0, 1, 2, 0x6C, 0x7F,
        0x09, 0, 16, 2, 0x6D, 0x7F,
        0x1C,
        0x27, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 0, 0, 16,
        0x24,
        0x09, 0, 1, 2, 0, 0x4B,
        0x00,
    ];

    [Fact]
    public void CombatWithAShopRequestRunsTheShopNotAFight()
    {
        // eclvm.pas:EclCombat, lines 920-936.
        var first = Stock(1, "first");
        var second = Stock(2, "second");
        var session = CreateSession(block =>
            block == 16 ? [first, second] : []);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.True(session.ShopRequested);
        Assert.Equal(0, session.Encounter.CreatureCount);

        var (stock, priceLevel) = session.BeginShop();

        Assert.Equal(16, priceLevel);
        // eclvm.pas:EclTreasure, lines 1080-1088: each item goes to the
        // front, so the block's order is reversed.
        Assert.Equal([second, first], stock);
        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.EnterShop));
        Assert.False(session.ShopRequested);
    }

    [Fact]
    public void LeavingTheShopResumesTheScriptWithoutSettlingCombat()
    {
        // eclvm.pas:EclCombat: the shop path calls no PostCombat, so the
        // combat result and post-combat flags stay; only the search bit
        // of the search flags is kept (lines 997-1000).
        var item = Stock(1, "first");
        var session = CreateSession(_ => [item]);
        Assert.True(session.InitializeScene(), session.Status);
        session.WorldMemory.WriteWord(KrynnZone1Registers.CombatResult, 7);
        session.WorldMemory.WriteWord(KrynnZone1Registers.NoCombatItems, 1);
        session.WorldMemory.WriteWord(KrynnZone1Registers.SearchFlags, 3);
        session.BeginShop();

        Assert.True(
            session.CompleteShop(Money.Empty with { Steel = 5 }),
            session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(
            7,
            session.WorldMemory.ReadWord(KrynnZone1Registers.CombatResult));
        Assert.Equal(
            1,
            session.WorldMemory.ReadWord(KrynnZone1Registers.NoCombatItems));
        Assert.Equal(
            1,
            session.WorldMemory.ReadWord(KrynnZone1Registers.SearchFlags));
        // The pool left in the shop becomes the treasure money; the goods
        // stay in the treasure until the next CLEAR MONSTERS.
        var treasure = session.ConsumeCombatTreasure();
        Assert.NotNull(treasure);
        Assert.Equal(Money.Empty with { Steel = 5 }, treasure.Money);
        Assert.Same(item, Assert.Single(treasure.Items));
    }

    [Fact]
    public void CombatWithoutAShopRequestIsStillAFightRequest()
    {
        var script = (byte[])ArmouryScript.Clone();
        script[2] = 0;
        var session = CreateSession(_ => [], script);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.False(session.ShopRequested);
        Assert.Throws<InvalidOperationException>(() => session.BeginShop());
    }

    private static ExplorationSession CreateSession(
        Func<byte, IReadOnlyList<Item>> treasureLoader,
        byte[]? instructions = null)
    {
        var code = new byte[0x60];
        var body = instructions ?? ArmouryScript;
        Array.Copy(body, 0, code, 0x20, body.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        return new(
            new Party([new Character(
                new(
                    new(1),
                    "Explorer",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())]),
            new GameClock(),
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            script,
            worldState: new KrynnWorldState(),
            fixedTreasureLoader: treasureLoader);
    }

    private static Item Stock(int id, string name) =>
        new(
            new(id),
            name,
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Value = 10,
        };

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
