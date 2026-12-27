using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationVaultTests
{
    // The shape of the outpost vault's deposit collection (ECL1 #17 at
    // $8877-$88DA), assembled synthetically at $8020: for positions 0..7,
    // LOAD CHARACTER; skip a member whose status ($7D00) reads 0; add its
    // steel ($7CC3) to the total at $7BAE and SAVE 0 into its steel. Then a
    // marker and EXIT.
    private static readonly byte[] DepositCollection =
    [
        0x09, 0, 0, 1, 0x79, 0x7F,                       // $8020 SAVE 0 -> $7F79
        0x0A, 1, 0x79, 0x7F,                             // $8026 LOAD CHARACTER [$7F79]
        0x03, 1, 0x00, 0x7D, 0, 0,                       // $802A COMPARE [$7D00], 0
        0x16,                                            // $8030 IF =
        0x01, 1, 0x45, 0x80,                             // $8031 GOTO $8045
        0x04, 1, 0xC3, 0x7C, 1, 0xAE, 0x7B, 1, 0xAE, 0x7B, // $8035 ADD steel, total -> total
        0x09, 0, 0, 1, 0xC3, 0x7C,                       // $803F SAVE 0 -> steel
        0x04, 0, 1, 1, 0x79, 0x7F, 1, 0x79, 0x7F,        // $8045 ADD 1, [$7F79] -> $7F79
        0x03, 1, 0x79, 0x7F, 0, 7,                       // $804E COMPARE [$7F79], 7
        0x19,                                            // $8054 IF >
        0x01, 1, 0x5D, 0x80,                             // $8055 GOTO $805D
        0x01, 1, 0x26, 0x80,                             // $8059 GOTO $8026
        0x09, 0, 1, 2, 0x00, 0x4B,                       // $805D SAVE 1 -> $4B00
        0x00,                                            // $8063 EXIT
    ];

    // The shape of the vault's withdrawal pay-out (ECL1 #17 at
    // $8AE1-$8B13): SAVE 255 mirrorDuel ($4CF5), CLEAR MONSTERS, TREASURE
    // of 80 steel and no items, COMBAT, then a marker.
    private static readonly byte[] WithdrawalPayout =
    [
        0x09, 0, 0xFF, 2, 0xF5, 0x4C,
        0x1C,
        0x27, 0, 0, 0, 0, 0, 0, 0, 0, 0, 80, 0, 0, 0, 0, 0, 0xFF,
        0x24,
        0x09, 0, 1, 2, 0x00, 0x4B,
        0x00,
    ];

    [Fact]
    public void DepositCollectsEachMembersSteelOnceAndStopsPastTheParty()
    {
        // eclvm.pas:EclLoadCharacter, lines 186-198, and
        // eclmenu.pas:SpecialReadZ1/SpecialWriteZ1, lines 510, 521-523 and
        // 599: positions past the party read status 0, so the last member
        // is not counted again.
        var first = CreateCharacter(1, steel: 150);
        var second = CreateCharacter(2, steel: 70);
        var session = CreateSession(
            DepositCollection,
            new Party([first, second]));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(220, session.WorldMemory.ReadWord(0x7BAE));
        Assert.Equal(0, first.Money.Steel);
        Assert.Equal(0, second.Money.Steel);
        Assert.Equal(8, session.WorldMemory.ReadWord(0x7F79));
    }

    // The shape of the vault's deposit accounting (ECL1 #17 at
    // $897B-$89C1), after the amount is read into $7F79 and the party's
    // steel is pooled at $7BAE: add the 20 fee, take it off again, credit
    // amount / 100 to the balance at $4C33, then charge amount + 20.
    private static readonly byte[] DepositAccounting =
    [
        0x09, 2, 0xFA, 0x00, 2, 0x79, 0x7F,               // SAVE 250 -> $7F79 (typed amount)
        0x09, 2, 0xEE, 0x02, 2, 0xAE, 0x7B,               // SAVE 750 -> $7BAE (pooled steel)
        0x04, 0, 20, 1, 0x79, 0x7F, 1, 0x79, 0x7F,        // ADD 20, amount -> amount
        0x05, 0, 20, 1, 0x79, 0x7F, 1, 0x79, 0x7F,        // SUBTRACT 20 from amount
        0x06, 1, 0x79, 0x7F, 0, 100, 1, 0x7C, 0x7F,       // DIVIDE amount, 100 -> $7F7C
        0x04, 1, 0x7C, 0x7F, 1, 0x33, 0x4C, 1, 0x33, 0x4C, // ADD lots, balance -> balance
        0x04, 0, 20, 1, 0x79, 0x7F, 1, 0x79, 0x7F,        // ADD 20, amount -> amount
        0x05, 1, 0x79, 0x7F, 1, 0xAE, 0x7B, 1, 0xAE, 0x7B, // SUBTRACT amount from pool
        0x00,
    ];

    [Fact]
    public void DepositChargesTheTypedAmountButCreditsWholeHundreds()
    {
        // SOURCE DEFECT: the original vault script (ECL1 #17, $897B-$89C1)
        // charges the typed amount plus the 20-steel fee but credits only
        // amount div 100 lots, so a deposit that is not a multiple of 100
        // loses the remainder: 250 costs 270 and stores 200. The defect is
        // in the game's script data, not the engine; the port runs the
        // script unchanged. See docs/archived/cok/reference/ecl-map-notes.md, "Known script
        // defects".
        var session = CreateSession(
            DepositAccounting,
            new Party([CreateCharacter(1, steel: 0)]));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(2, session.WorldMemory.ReadWord(0x4C33));
        Assert.Equal(480, session.WorldMemory.ReadWord(0x7BAE));
    }

    [Fact]
    public void WithdrawalRunsOnlyThePostCombatTreasure()
    {
        // eclvm.pas:EclCombat, lines 920 and 954-966: with no monsters,
        // shop or temple, COMBAT runs PostCombat alone.
        var session = CreateSession(
            WithdrawalPayout,
            new Party([CreateCharacter(1, steel: 0)]));

        Assert.True(session.InitializeScene(), session.Status);

        Assert.Equal(EclEventKind.Combat, session.InteractionKind);
        Assert.True(session.PostCombatOnlyRequested);
        Assert.False(session.ShopRequested);
        Assert.True(session.CombatWithholdsExperience);
        var treasure = session.ConsumeCombatTreasure();
        Assert.NotNull(treasure);
        Assert.Equal(Money.Empty with { Steel = 80 }, treasure.Money);
        Assert.Empty(treasure.Items);

        Assert.True(
            session.SubmitCombat(CombatOutcome.PlayerVictory, 0, 0, false),
            session.Status);

        Assert.False(session.AwaitingEclInput);
        Assert.Equal(1, session.WorldMemory.ReadWord(0x4B00));
    }

    [Fact]
    public void CombatWithATempleRequestIsNotPostCombatOnly()
    {
        var session = CreateSession(
            WithdrawalPayout,
            new Party([CreateCharacter(1, steel: 0)]));
        Assert.True(session.InitializeScene(), session.Status);

        session.WorldMemory.WriteWord(KrynnZone1Registers.EnterTemple, 1);

        Assert.False(session.PostCombatOnlyRequested);
    }

    private static Character CreateCharacter(int id, long steel) =>
        new(
            new(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Money = Money.Empty with { Steel = steel },
        };

    private static ExplorationSession CreateSession(
        byte[] instructions,
        Party party)
    {
        var code = new byte[0x100];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8020],
            code,
            0);
        return new(
            party,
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
            fixedTreasureLoader: _ => []);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
