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

public sealed class ExplorationTempleTests
{
    // The outpost Temple's shape (ECL1 #17 at $87AF): CLEAR MONSTERS,
    // SAVE 1 -> $7EE2 (zone1 enterTemple, byte $5C4), COMBAT; then a
    // marker so the test can see the script resume.
    private static readonly byte[] TempleScript =
    [
        0x1C,
        0x09, 0, 1, 1, 0xE2, 0x7E,
        0x24,
        0x09, 0, 1, 2, 0, 0x4B,
        0x00,
    ];

    [Fact]
    public void CombatWithATempleRequestRunsTheTempleNotAFight()
    {
        // eclvm.pas:EclCombat, lines 920 and 937-939.
        var session = CreateSession(TempleScript);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.True(session.TempleRequested);
        Assert.False(session.ShopRequested);
        Assert.False(session.PostCombatOnlyRequested);

        session.BeginTemple();

        Assert.Equal(
            0,
            session.WorldMemory.ReadWord(KrynnZone1Registers.EnterTemple));
        Assert.False(session.TempleRequested);
    }

    [Fact]
    public void LeavingTheTempleResumesTheScriptWithoutSettlingCombat()
    {
        // eclvm.pas:EclCombat, lines 937-952 and 995-1000: no PostCombat;
        // only the search bit is kept. temple.pas:TempleMainMenu leaves
        // its pool in the treasure money.
        var session = CreateSession(TempleScript);
        Assert.True(session.InitializeScene(), session.Status);
        session.WorldMemory.WriteWord(KrynnZone1Registers.CombatResult, 7);
        session.WorldMemory.WriteWord(KrynnZone1Registers.SearchFlags, 3);
        session.BeginTemple();

        Assert.True(
            session.CompleteTemple(Money.Empty with { Steel = 9 }),
            session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal("Temple closed.", session.Status);
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(
            7,
            session.WorldMemory.ReadWord(KrynnZone1Registers.CombatResult));
        Assert.Equal(
            1,
            session.WorldMemory.ReadWord(KrynnZone1Registers.SearchFlags));
        Assert.Equal(
            Money.Empty with { Steel = 9 },
            session.ConsumeCombatTreasure()?.Money);
    }

    [Fact]
    public void AShopRequestIsServedBeforeATempleRequest()
    {
        // eclvm.pas:EclCombat, lines 921 and 937: enterShop is tested
        // first.
        byte[] script =
        [
            0x1C,
            0x09, 0, 1, 1, 0xE2, 0x7E,
            0x09, 0, 1, 2, 0x6C, 0x7F,
            0x24,
            0x00,
        ];
        var session = CreateSession(script);

        Assert.True(session.InitializeScene(), session.Status);

        Assert.True(session.ShopRequested);
        Assert.False(session.TempleRequested);
        Assert.Throws<InvalidOperationException>(() => session.BeginTemple());
    }

    private static ExplorationSession CreateSession(byte[] body)
    {
        var code = new byte[0x60];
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
            worldState: new KrynnWorldState());
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
