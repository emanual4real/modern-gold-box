using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolMissileTests
{
    private const byte Sword = 1, Dagger = 2, Bow = 3, Arrow = 0x49;

    private sealed class Seeded(int seed) : IRandom
    {
        private readonly Random random = new(seed);

        public int Next(int minimumInclusive, int maximumInclusive) => random.Next(minimumInclusive, maximumInclusive + 1);
    }

    private sealed class Map : IDungeonArenaSource
    {
        public byte GetBarrierType(int x, int y, GridDirection direction) => 1;

        public byte GetWallType(int x, int y, GridDirection direction) => 0;

        public byte GetMapEvent(int x, int y) => 0;
    }

    // Flags (RES12.PAS:93-96): $10 is the weapon itself, $08 fires ammunition, $01 of it arrows; $14 thrown.
    private static readonly BaseItemTable Items = Table(
        (Sword, Weapon(hands: 1, dice: 8, range: 1, flags: 0x04)),
        (Dagger, Weapon(hands: 1, dice: 4, range: 4, flags: 0x14, rate: 2)),
        (Bow, Weapon(hands: 2, dice: 6, range: 20, flags: 0x0B, rate: 4)),
        (Arrow, Weapon(slot: 11, hands: 0, dice: 0, range: 0, flags: 0)));

    // OVL13.PAS:532-574: a bow's rate, no more than the arrows held, and at least one.
    [Theory]
    [InlineData(20, 2)]
    [InlineData(1, 1)]
    public void ABowShootsItsRateWithinItsArrows(byte arrows, byte attacks)
    {
        var archer = Archer(arrows);
        var session = Session([archer], [Creature("orc", 60, side: 1)], 1);

        Play(session, () => Arrows(archer) != arrows);

        Assert.Equal(arrows - attacks, Arrows(archer));
    }

    // OVL13.PAS:935-1012: the shots come off the stack, the emptied stack leaves the archer, and each shot flies.
    [Fact]
    public void ArrowsFlyAndAreUsedUp()
    {
        var archer = Archer(2);
        var session = Session([archer], [Creature("orc", 90, side: 1, toHit: 1)], 1);

        var flights = Play(session, () => !archer.Items.Any(item => item.Type == Arrow));

        Assert.NotEmpty(flights);
        Assert.DoesNotContain(archer.Items, item => item.Type == Arrow);
        Assert.Empty(session.Fight.Dropped);
    }

    // OVL13.PAS:935-1012: a thrown weapon that is used up joins the treasure, not readied.
    [Fact]
    public void AThrownDaggerIsLeftToPickUp()
    {
        var thrower = Creature("Ann", 90, side: 0);
        thrower.Items.Add(Item(Dagger, quantity: 0, readied: true));
        var session = Session([thrower], [Creature("orc", 90, side: 1, toHit: 1)], 1);

        Play(session, () => session.Fight.Dropped.Count > 0);

        var dropped = Assert.Single(session.Fight.Dropped);
        Assert.Equal((Dagger, false), (dropped.Type, dropped.Equipped));
        Assert.Empty(thrower.Items);
    }

    // OVL09.PAS, UseBestItem: with an enemy beside it an archer puts the bow away for a sword.
    [Fact]
    public void AnArcherWithAnEnemyBesideThemTakesTheSword()
    {
        var archer = Archer(20);
        archer.Items.Add(Item(Sword, quantity: 0, readied: false));
        var session = Session([archer], [Creature("orc", 90, side: 1, toHit: 1)], 0);

        Play(session, () => archer.Items.Single(item => item.Type == Sword).Equipped);

        Assert.True(archer.Items.Single(item => item.Type == Sword).Equipped);
        Assert.False(archer.Items.Single(item => item.Type == Bow).Equipped);
    }

    private static int Arrows(PoolCharacter archer) => archer.Items.FirstOrDefault(item => item.Type == Arrow)?.Quantity ?? 0;

    private static List<FlightPath> Play(PoolFightSession session, Func<bool> until)
    {
        List<FlightPath> flights = [];
        for (var turn = 0; turn < 500 && !until() && session.Step(); turn++)
        {
            flights.AddRange(session.TakeFlights());
        }
        flights.AddRange(session.TakeFlights());
        return flights;
    }

    private static PoolFightSession Session(PoolCharacter[] party, PoolCharacter[] monsters, int distance)
    {
        var random = new Seeded(1);
        var arena = PoolDungeonArena.Build(new Map(), 8, 8, 0, random);
        var battle = PoolBattleSetup.Create(
            party, monsters, arena, new(GridDirection.North, distance, Map: new Map(), PartyX: 8, PartyY: 8), 50, Items);
        return new(battle, party, new(0, 0, 0, 0, 50, 0), Items, random);
    }

    private static PoolCharacter Archer(byte arrows)
    {
        var archer = Creature("Ann", 90, side: 0);
        archer.Items.Add(Item(Bow, quantity: 0, readied: true));
        archer.Items.Add(Item(Arrow, arrows, readied: true));
        return archer;
    }

    private static PoolCharacter Creature(string name, byte hitPoints, int side, byte toHit = 40)
    {
        var character = new PoolCharacter
        {
            Name = name,
            Race = side == 0 ? Race.Human : Race.Monster,
            Side = (byte)side,
            CombatSize = 1,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            ToHit = toHit,
            BaseArmorClass = 50,
            BaseDamageRolls = 1,
            BaseDamageSides = 2,
            Attacks = 2,
            Movement = 12,
            ItemBits = 0xFF,
            UsesStrength = false,
        };
        character.Abilities.AsSpan().Fill(10);
        return character;
    }

    private static Item Item(byte type, byte quantity, bool readied) =>
        new("item", type, [0, 0, 0], 0, 0, readied, 0, false, 1, quantity, 0, 0, 0, 0, null);

    private static BaseItem Weapon(byte hands, byte dice, byte range, byte flags, byte rate = 0, byte slot = 0) =>
        new(slot, hands, 1, dice, 0, rate, 0, 0, 0, 1, dice, 0, range, 0xFF, flags, 0);

    private static BaseItemTable Table(params (byte Type, BaseItem Item)[] entries)
    {
        var items = new BaseItem[Arrow + 1];
        foreach (var (type, item) in entries)
        {
            items[type] = item;
        }
        return new(items);
    }
}
