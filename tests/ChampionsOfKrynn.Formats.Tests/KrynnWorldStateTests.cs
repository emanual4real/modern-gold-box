using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Game;
using System.Buffers.Binary;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class KrynnWorldStateTests
{
    [Fact]
    public void StoresSourceGameDelayWord()
    {
        var state = new KrynnWorldState();

        state.SetGameDelay(9);

        Assert.Equal(9, state.GameDelay);
        Assert.Equal(0x09, state.Zone0[0x1F8]);
        Assert.Equal(0, state.Zone0[0x1F9]);
    }

    [Fact]
    public void StoresSourceDifficultyWord()
    {
        // camp.pas:864-879 and vars base $4B00: $4CF4 is byte $3E8.
        var state = new KrynnWorldState();

        state.SetDifficulty(5);

        Assert.Equal(5, state.Difficulty);
        Assert.Equal(0x05, state.Zone0[0x3E8]);
        Assert.Equal(0, state.Zone0[0x3E9]);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => state.SetDifficulty(0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => state.SetDifficulty(6));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(0x100, true)]
    public void ReadsAntiMagicFromItsSourceWord(
        int sourceValue,
        bool expected)
    {
        // c_gbvm.pas:ANTI_MAGIC is $4BE5, byte $1CA of zone 0;
        // viewchar.pas:485 tests the whole word against zero.
        var state = new KrynnWorldState();
        BinaryPrimitives.WriteUInt16LittleEndian(
            state.Zone0Storage.Span.Slice(0x1CA, sizeof(ushort)),
            checked((ushort)sourceValue));

        Assert.Equal(expected, state.AntiMagic);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(0x100, true)]
    public void ReadsWildOnFromItsSourceWord(
        int sourceValue,
        bool expected)
    {
        // types.pas:503-504: zone0^.wildOn is the word at $3EE (GBVM
        // $4CF7); explore.pas:420 tests it against zero.
        var state = new KrynnWorldState();
        BinaryPrimitives.WriteUInt16LittleEndian(
            state.Zone0Storage.Span.Slice(0x3EE, sizeof(ushort)),
            checked((ushort)sourceValue));

        Assert.Equal(expected, state.WildernessOn);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(1, 3, 0)]
    [InlineData(2, 65_535, 0)]
    public void ReadsMageRobeBonusFromTheSourceWords(
        byte robeOrder,
        int sourceValue,
        byte expected)
    {
        // camp.pas:359-365 reads zone words $4CF9/$4CFA (byte offsets
        // $3F2/$3F4) and treats every value other than 1 or 2 as zero.
        var state = new KrynnWorldState();
        BinaryPrimitives.WriteUInt16LittleEndian(
            state.Zone0Storage.Span.Slice(
                0x3F0 + robeOrder * sizeof(ushort),
                sizeof(ushort)),
            checked((ushort)sourceValue));

        Assert.Equal(
            expected,
            state.MageRobeBonusSpells(robeOrder));
    }

    [Fact]
    public void RobeOrderZeroHasNoBonus()
    {
        // camp.pas:359 tests robeOrder > 0 before reading the zone word.
        var state = KrynnWorldState.CreateNewGame();

        Assert.Equal(
            0,
            state.MageRobeBonusSpells(0));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 0)]
    public void NewGameRobeBonusComesFromTheInitialPhaseWords(
        byte robeOrder,
        byte expected)
    {
        // gameinit.pas:122-124 sets $4CF9, $4CFA and $4CFB to 2; camp.pas:
        // 360-365 reads vars[robeOrder + $4CF8] for any order, so order 3
        // reads $4CFB and order 4 the zero counter word $4CFC.
        var state = KrynnWorldState.CreateNewGame();

        Assert.Equal(
            expected,
            state.MageRobeBonusSpells(robeOrder));
    }

    [Fact]
    public void EveryRobeOrderByteReadsItsZoneWord()
    {
        // vars[255 + $4CF8] is $4DF7, inside zone 0 ($4B00..$4EFF,
        // c_gbvm.pas:8-9): byte offset $3F0 + 255 * 2.
        var state = new KrynnWorldState();
        BinaryPrimitives.WriteUInt16LittleEndian(
            state.Zone0Storage.Span.Slice(0x3F0 + 255 * 2, 2),
            1);

        Assert.Equal(
            1,
            state.MageRobeBonusSpells(255));
    }

    [Fact]
    public void RobeBonusFollowsThePhaseTheClockSteps()
    {
        // gametime.pas:55-68: the second ornament ($1FD, limit 1) steps
        // its phase $4CFA once its counter has reached 1, 3 wrapping to 0;
        // robe order 2 reads that word (camp.pas:360-365).
        var state = KrynnWorldState.CreateNewGame();
        var bonuses = new List<byte>();
        for (var hour = 0; hour < 8; hour++)
        {
            state.AdvanceTopJunctions();
            bonuses.Add(state.MageRobeBonusSpells(2));
        }

        // Phase 2 (counter 0 -> 1), 3, 3, 0, 0, 1, 1, 2.
        Assert.Equal([2, 0, 0, 0, 0, 1, 1, 2], bonuses);
    }

    [Fact]
    public void RejectsGameDelayAboveSourceRange()
    {
        var state = new KrynnWorldState();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => state.SetGameDelay(10));
    }

    [Fact]
    public void StoresSourceAttackedAllyWord()
    {
        var state = new KrynnWorldState();

        state.SetAttackedAlly(true);

        Assert.True(state.AttackedAlly);
        Assert.Equal(1, state.Zone1[0x666]);
        state.SetAttackedAlly(false);
        Assert.False(state.AttackedAlly);
    }

    [Fact]
    public void StoresCombatEncounterRegisters()
    {
        var state = new KrynnWorldState();

        state.SetEncounterDistance(7);
        state.SetEncounterMorale(73);
        state.SetCombatResult(0x81);
        state.SetMonstersDefeated(12);
        state.SetMoveLocked(255);
        state.SetSearchFlags(3);
        state.SetSurpriseMask(2);
        state.SetPartyMovementModifier(6);
        state.SetPreviousEclId(27);

        Assert.Equal(7, state.EncounterDistance);
        Assert.Equal(73, state.EncounterMorale);
        Assert.Equal(0x81, state.CombatResult);
        Assert.Equal(12, state.MonstersDefeated);
        Assert.Equal(255, state.MoveLocked);
        Assert.Equal(3, state.SearchFlags);
        Assert.Equal(2, state.SurpriseMask);
        Assert.Equal(6, state.PartyMovementModifier);
        Assert.Equal(27, state.PreviousEclId);
    }

    [Fact]
    public void TopJunctionsStepAtTheirSourceLimits()
    {
        // gametime.pas:46-75: each ornament counts up to its limit
        // (8, 1 and 6), then restarts and steps its phase through
        // 0..3, so the phases advance every 9, 2 and 7 calls.
        var state = new KrynnWorldState();

        for (var call = 1; call <= 252; call++)
        {
            state.AdvanceTopJunctions();

            Assert.Equal(call / 9 % 4, state.TopJunction(0));
            Assert.Equal(call / 2 % 4, state.TopJunction(1));
            Assert.Equal(call / 7 % 4, state.TopJunction(2));
        }
    }

    [Fact]
    public void StoresRestInterruptionWords()
    {
        // types.pas:534-537: restPeriod at $5A4, interruptPct at $5A6.
        var state = new KrynnWorldState();

        state.SetRestInterruption(36, 15);

        Assert.Equal(36, state.RestPeriod);
        Assert.Equal(15, state.RestInterruptChance);
        Assert.Equal(36, state.Zone1[0x5A4]);
        Assert.Equal(15, state.Zone1[0x5A6]);
    }
}
