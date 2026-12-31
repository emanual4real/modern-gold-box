using ModernGoldBox.Scripting;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclVirtualMachineTests
{
    [Fact]
    public void ResolvesLiteralsAndGbvmAddresses()
    {
        var session = CreateSession([]);
        session.Memory.WriteWord(0x4B00, 42);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        Assert.Equal(
            7,
            machine.ResolveOperand(
                session,
                new(EclOperandKind.ByteLiteral, 7)));
        Assert.Equal(
            42,
            machine.ResolveOperand(
                session,
                new(EclOperandKind.WordAddress, 0x4B00)));
    }

    // eclmenu.pas:GetEclVar (243-261): a string's address read as a number is the address.
    [Fact]
    public void AStringAddressReadAsANumberIsTheAddress()
    {
        var session = CreateSession([]);

        Assert.Equal(
            0x4B00,
            new EclVirtualMachine(new FixedRandom(1)).ResolveOperand(session, new(EclOperandKind.StringAddress, 0x4B00)));
    }

    // eclvm.pas:EclCall (1722-1763): an address outside its cases does nothing.
    [Fact]
    public void ACallToAnUnlistedAddressDoesNothing()
    {
        var session = CreateSession([0x2D, 2, 0x34, 0x12]);

        var result = new EclVirtualMachine(new FixedRandom(1)).Execute(session);

        Assert.Null(result.Event);
    }

    [Fact]
    public void SaveAndArithmeticWriteResolvedValues()
    {
        var session = CreateSession(
        [
            0x09, 0, 7, 2, 0x00, 0x4B,
            0x04, 0, 4, 0, 5, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var saved = machine.Execute(session);
        var arithmetic = machine.Execute(session);

        Assert.Equal((ushort)7, saved.WrittenValue);
        Assert.Equal((ushort)9, arithmetic.WrittenValue);
        Assert.Equal(9, session.Memory.ReadWord(0x4B00));
    }

    [Fact]
    public void SaveWritesInlineStringToGbvmStringAddress()
    {
        var session = CreateSession(
        [
            0x09,
            0x80, 1, 0x04,
            0x81, 0x00, 0x4B,
            0x00,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.False(result.WroteMemory);
        Assert.Equal("A", session.Memory.ReadString(0x4B00));
    }

    [Fact]
    public void DivisionStoresRemainder()
    {
        var session = CreateSession(
        [
            0x06, 0, 7, 0, 2, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal((ushort)3, result.WrittenValue);
        Assert.Equal(1, machine.DivisionRemainder);
    }

    [Fact]
    public void DivisionWritesTheRemainderToZoneOneDivRem()
    {
        // eclvm.pas:EclArithmetic, line 132, and types.pas:550: divRem is
        // the zone-1 word at $7F3F, which the vault's View Balance prints.
        var session = CreateSession(
        [
            0x06, 0, 23, 0, 10, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.Equal(2, session.Memory.ReadWord(0x4B00));
        Assert.Equal(3, session.Memory.ReadWord(0x7F3F));
        Assert.Equal(3, session.Memory.ReadWord(
            KrynnZone1Registers.DivisionRemainder));
    }

    [Fact]
    public void ByteAddressOperandsServeAsDestinations()
    {
        // eclmenu.pas:LoadEclVars, lines 219-222, gives type 3 a high
        // byte, and SAVE, the arithmetic commands and INPUT NUMBER join the
        // two bytes into the address whatever the type (eclvm.pas:162, 126
        // and 390). The vault writes $7BAE and $7F79 this way.
        var session = CreateSession(
        [
            0x09, 0, 9, 3, 0xAE, 0x7B,
            0x04, 3, 0xAE, 0x7B, 0, 5, 3, 0x79, 0x7F,
            0x0F, 0, 4, 3, 0x79, 0x7F,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);
        machine.Execute(session);
        var input = machine.Execute(session);

        Assert.Equal(9, session.Memory.ReadWord(0x7BAE));
        Assert.Equal(14, session.Memory.ReadWord(0x7F79));
        Assert.Equal(EclEventKind.InputNumber, input.Event?.Kind);
        Assert.Equal((ushort)0x7F79, input.Event?.DestinationAddress);
    }

    [Fact]
    public void GosubAndReturnRestoreInstructionPointer()
    {
        // eclvm.pas:EclGosubCmd (lines 86-90) loads the argument first, so
        // eclmenu.pas:EclGosub (lines 1007-1019) pushes the address after
        // the command ($8018) and jumps to the argument.
        var code = new byte[16];
        new byte[] { 0x02, 2, 0x20, 0x80, 0x00 }.CopyTo(code, 0);
        code[12] = 0x13;
        var session = CreateSession(code);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);
        Assert.Equal(0x8020, session.State.InstructionPointer);
        var returned = machine.Execute(session);

        Assert.Equal(0x8018, session.State.InstructionPointer);
        Assert.False(returned.Stopped);
    }

    [Fact]
    public void CompareSetsSixRelationalFlags()
    {
        // eclmenu.pas:EclCompareInt, lines 998-1004: =, <>, <, >, <=, >=
        // in flags 0..5.
        var session = CreateSession(
        [
            0x03, 0, 4, 0, 9,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.False(machine.ComparisonFlags[0]);
        Assert.True(machine.ComparisonFlags[1]);
        Assert.True(machine.ComparisonFlags[2]);
        Assert.True(machine.ComparisonFlags[4]);
        Assert.False(machine.ComparisonFlags[3]);
        Assert.False(machine.ComparisonFlags[5]);
    }

    [Fact]
    public void RandomWritesInclusiveZeroBasedRoll()
    {
        var session = CreateSession(
        [
            0x08, 0, 3, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(3));

        var result = machine.Execute(session);

        Assert.Equal((ushort)3, result.WrittenValue);
    }

    [Fact]
    public void UnsupportedOpcodeFailsExplicitly()
    {
        var session = CreateSession([0xFF]);

        Assert.Throws<NotSupportedException>(
            () => new EclVirtualMachine(new FixedRandom(1)).Execute(session));
    }

    [Fact]
    public void AndOrAndStoresByteAndUpdatesComparisons()
    {
        var session = CreateSession(
        [
            0x2F, 0, 0xF0, 0, 0x0F, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal((ushort)0, result.WrittenValue);
        Assert.True(machine.ComparisonFlags[0]);
    }

    [Fact]
    public void GetAndSaveTableUseBoundedAddressAddition()
    {
        var session = CreateSession(
        [
            0x2A, 2, 0x00, 0x4B, 0, 2, 2, 0x01, 0x4B,
            0x35, 0, 9, 2, 0x00, 0x4B, 0, 3,
        ]);
        session.Memory.WriteWord(0x4B02, 8);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var read = machine.Execute(session);
        var written = machine.Execute(session);

        Assert.Equal((ushort)8, read.WrittenValue);
        Assert.Equal((ushort)9, written.WrittenValue);
        Assert.Equal(9, session.Memory.ReadWord(0x4B03));
    }

    [Fact]
    public void ClockEmitsAmountAndUnitWithoutMutatingMemory()
    {
        var session = CreateSession(
        [
            0x34, 0, 5, 0, 3,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal((ushort)5, result.ClockAmount);
        Assert.Equal(ModernGoldBox.Core.GameClockUnit.Hour, result.ClockUnit);
    }

    [Theory]
    [InlineData(0x25)]
    [InlineData(0x26)]
    public void ComputedJumpUsesZeroBasedSelector(byte opcode)
    {
        var session = CreateSession(
        [
            opcode, 0, 1, 0, 2,
            2, 0x20, 0x80,
            2, 0x24, 0x80,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.Equal(0x8024, session.State.InstructionPointer);
        Assert.Equal(opcode == 0x26 ? 1 : 0, session.State.ReturnDepth);
    }

    [Fact]
    public void OnGosubReturnsAfterTargetList()
    {
        var code = new byte[0x10];
        code[0] = 0x26;
        code[1] = 0;
        code[2] = 0;
        code[3] = 0;
        code[4] = 1;
        code[5] = 2;
        code[6] = 0x20;
        code[7] = 0x80;
        code[12] = 0x13;
        var session = CreateSession(code);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(0x801C, session.State.InstructionPointer);
        Assert.Equal(0, session.State.ReturnDepth);
    }

    [Fact]
    public void ComputedJumpPastListContinuesAfterInstruction()
    {
        var session = CreateSession(
        [
            0x25, 0, 3, 0, 2,
            2, 0x20, 0x80,
            2, 0x24, 0x80,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.Equal(0x801F, session.State.InstructionPointer);
        Assert.Equal(0, session.State.ReturnDepth);
    }

    [Theory]
    [InlineData(0x0D, EclEventKind.Approach)]
    [InlineData(0x1C, EclEventKind.ClearMonsters)]
    [InlineData(0x31, EclEventKind.SpriteOff)]
    [InlineData(0x33, EclEventKind.PrintReturn)]
    [InlineData(0x3A, EclEventKind.Delay)]
    [InlineData(0x3D, EclEventKind.ClearBox)]
    [InlineData(0x3E, EclEventKind.DumpCharacter)]
    public void EmitsNoOperandEvent(byte opcode, EclEventKind kind)
    {
        var session = CreateSession([opcode]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Null(result.Event?.Value);
        Assert.False(result.Stopped);
    }

    [Fact]
    public void PictureEmitsResolvedByteValue()
    {
        var session = CreateSession(
        [
            0x0E, 0, 121,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal(EclEventKind.Picture, result.Event?.Kind);
        Assert.Equal((ushort)121, result.Event?.Value);
    }

    [Theory]
    [InlineData(0x0F, EclEventKind.InputNumber, null)]
    [InlineData(0x10, EclEventKind.InputString, 40)]
    public void InputEmitsDestinationAndLength(
        byte opcode,
        EclEventKind kind,
        int? maximumLength)
    {
        var session = CreateSession(
        [
            opcode, 0, 0, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Equal((ushort)0x4B00, result.Event?.DestinationAddress);
        Assert.Equal(maximumLength, result.Event?.MaximumLength);
    }

    [Theory]
    [InlineData(0x11, false)]
    [InlineData(0x12, true)]
    public void PrintSupportsNumericAndStringOperands(
        byte opcode,
        bool clear)
    {
        var session = CreateSession([opcode, 0, 42]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal(EclEventKind.Print, result.Event?.Kind);
        Assert.Equal("42", result.Event?.Text);
        Assert.Equal(clear, result.Event?.Clear);
    }

    [Fact]
    public void CompareUsesOrdinalStringOrdering()
    {
        // eclmenu.pas:EclCompareStr, lines 985-994: Pascal string
        // comparison orders by character code ("D" before "H").
        var session = CreateSession(
        [
            0x03,
            0x80, 1, 0x04,
            0x80, 1, 0x08,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.False(machine.ComparisonFlags[0]);
        Assert.True(machine.ComparisonFlags[1]);
        Assert.True(machine.ComparisonFlags[2]);
        Assert.True(machine.ComparisonFlags[4]);
        Assert.False(machine.ComparisonFlags[3]);
        Assert.False(machine.ComparisonFlags[5]);
    }

    [Fact]
    public void CompareWithOneStringComparesItWithTheEntryAnEarlierCommandLeft()
    {
        // eclvm.pas:EclCompare, lines 102-105: with one string argument,
        // gbStrings[1] is that string and gbStrings[2] is left from the
        // earlier COMPARE ("A" and "B"), so "B" is compared with "B".
        var session = CreateSession(
        [
            0x03, 0x80, 1, 0x04, 0x80, 1, 0x08,
            0x03, 0, 1, 0x80, 1, 0x08,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));
        machine.Execute(session);

        machine.Execute(session);

        Assert.True(machine.ComparisonFlags[0]);
        Assert.False(machine.ComparisonFlags[1]);
        Assert.Equal(["B", "B"], session.StringSlots.Take(2));
    }

    [Fact]
    public void CompareWithOneStringFirstComparesItWithAnEmptyEntry()
    {
        // gbStrings starts empty (a zeroed global): "A" against "".
        var session = CreateSession(
        [
            0x03, 0x80, 1, 0x04, 0, 1,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.False(machine.ComparisonFlags[0]);
        Assert.True(machine.ComparisonFlags[3]);
        Assert.True(machine.ComparisonFlags[5]);
    }

    [Theory]
    [InlineData(0x0B, EclEventKind.LoadMonster)]
    [InlineData(0x0C, EclEventKind.SetupMonster)]
    [InlineData(0x21, EclEventKind.LoadFiles)]
    [InlineData(0x37, EclEventKind.LoadPieces)]
    public void EmitsResolvedMapAndMonsterSetupValues(
        byte opcode,
        EclEventKind kind)
    {
        var session = CreateSession(
        [
            opcode,
            0, 1,
            0, 2,
            0, 3,
        ]);

        var result = new EclVirtualMachine(
            new FixedRandom(1)).Execute(session);

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Equal(new ushort[] { 1, 2, 3 }, result.Event?.Values);
    }

    [Fact]
    public void CombatEmitsBlockingEvent()
    {
        var session = CreateSession([0x24]);

        var result = new EclVirtualMachine(
            new FixedRandom(1)).Execute(session);

        Assert.Equal(EclEventKind.Combat, result.Event?.Kind);
    }

    [Fact]
    public void NewScriptStopsCurrentSessionAndEmitsId()
    {
        var session = CreateSession([0x20, 0, 12]);

        var result = new EclVirtualMachine(
            new FixedRandom(1)).Execute(session);

        Assert.True(result.Stopped);
        Assert.True(session.State.Stopped);
        Assert.Equal(EclEventKind.NewScript, result.Event?.Kind);
        Assert.Equal((ushort)12, result.Event?.Value);
    }

    [Theory]
    [InlineData(0x0A, EclEventKind.LoadCharacter, 1)]
    [InlineData(0x2E, EclEventKind.Damage, 5)]
    [InlineData(0x32, EclEventKind.FindItem, 1)]
    [InlineData(0x36, EclEventKind.AddNpc, 2)]
    [InlineData(0x3F, EclEventKind.FindSpecial, 1)]
    [InlineData(0x40, EclEventKind.DestroyItems, 1)]
    [InlineData(0x41, EclEventKind.AwardExperience, 2)]
    public void EmitsCharacterAndItemOwnedEvents(
        byte opcode,
        EclEventKind kind,
        int count)
    {
        var code = new List<byte> { opcode };
        for (byte index = 1; index <= count; index++)
        {
            code.AddRange([0, index]);
        }

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(CreateSession(code.ToArray()));

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Equal(
            Enumerable.Range(1, count).Select(value => (ushort)value),
            result.Event?.Values);
    }

    [Theory]
    [InlineData(0x27, EclEventKind.Treasure, 8)]
    [InlineData(0x28, EclEventKind.Rob, 3)]
    [InlineData(0x38, EclEventKind.ProgramMenu, 1)]
    public void EmitsExternalDomainEvents(
        byte opcode,
        EclEventKind kind,
        int count)
    {
        var code = new List<byte> { opcode };
        for (byte index = 1; index <= count; index++)
        {
            code.AddRange([0, index]);
        }

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(CreateSession(code.ToArray()));

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Equal(count, result.Event?.Values?.Count);
    }

    [Fact]
    public void EncounterMenuTakesRawAddressAndStringMessages()
    {
        // eclvm.pas:EclEncounter, lines 1260-1268: argument 4 is the raw
        // operand word (line 1264) and arguments 10-12 are gbStrings 1-3
        // (line 1266). Operand types follow ECL1 #33, the cleric encounter.
        var session = CreateSession(
        [
            0x29,
            0, 0x23,
            0, 2,
            0, 0x29,
            1, 0x79, 0x7F,
            0, 0, 0, 3, 0, 0, 0, 3, 0, 4,
            0x81, 0x10, 0x4B,
            0x81, 0x20, 0x4B,
            0x81, 0x30, 0x4B,
            0, 12,
            0, 12,
        ]);
        session.Memory.WriteWord(0x7F79, 99);
        session.Memory.WriteString(0x4B10, "NEAR");
        session.Memory.WriteString(0x4B20, string.Empty);
        session.Memory.WriteString(0x4B30, "FAR");

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(EclEventKind.EncounterMenu, result.Event?.Kind);
        Assert.Equal((ushort)0x7F79, result.Event?.DestinationAddress);
        Assert.Equal(["NEAR", "", "FAR"], result.Event?.Options);
        Assert.Equal(
            new ushort[] { 0x23, 2, 0x29, 0, 3, 0, 3, 4, 12, 12 },
            result.Event?.Values);
        var setup = EclEncounterMenuEvent.FromEvent(result.Event!);
        Assert.Equal((ushort)0x7F79, setup.ResultAddress);
        Assert.Equal(new byte[] { 0, 3, 0, 3, 4 }, setup.Reactions);
    }

    [Fact]
    public void EncounterMenuShowsTheStringEntriesEarlierCommandsLeft()
    {
        // eclvm.pas:EclEncounter, line 1266 copies gbStrings 1-3 whatever
        // the argument types. COMPARE's two strings fill entries 1 and 2
        // (eclmenu.pas:LoadEclVars, lines 223-237), and PRINT of a number
        // puts it in entry 1 (eclvm.pas:EclPrint, line 418); entry 3 is
        // still empty.
        var code = new List<byte>
        {
            0x03, 0x81, 0x10, 0x4B, 0x81, 0x20, 0x4B,
            0x11, 0, 7,
        };
        code.AddRange(Encounter(numericMessages: true));
        var session = CreateSession(code.ToArray());
        session.Memory.WriteString(0x4B10, "A");
        session.Memory.WriteString(0x4B20, "B");
        var machine = new EclVirtualMachine(new FixedRandom(1));
        machine.Execute(session);
        machine.Execute(session);

        var result = machine.Execute(session);

        Assert.Equal(EclEventKind.EncounterMenu, result.Event?.Kind);
        Assert.Equal(["7", "B", ""], result.Event?.Options);
    }

    [Fact]
    public void EncounterMenuMovesALaterStringUp()
    {
        // Lines 223-237: the first string argument takes entry 1 wherever
        // it is, here argument 12 after two numbers.
        var numeric = Encounter(numericMessages: true);
        // Arguments 12-14: the string, then 13 and 14 as before.
        byte[] code = [.. numeric[..^6], 0x81, 0x30, 0x4B, 0, 13, 0, 14];
        var session = CreateSession(code);
        session.Memory.WriteString(0x4B30, "FAR");

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(["FAR", "", ""], result.Event?.Options);
    }

    [Fact]
    public void ASkippedCommandStillFillsTheStringEntries()
    {
        // eclmenu.pas:SkipEclCmd, lines 1079-1081 run LoadEclVars over
        // the skipped PRINT's argument.
        var session = CreateSession([0x11, 0x81, 0x10, 0x4B]);
        session.Memory.WriteString(0x4B10, "SKIPPED");

        session.SkipCommand();

        Assert.Equal("SKIPPED", session.StringSlots[0]);
    }

    [Fact]
    public void MenuOptionsTakeTheEntriesFromTheFirst()
    {
        // eclvm.pas:EclVMenu, lines 620-625: the options are a second
        // LoadEclVars call, so they number from entry 1 again over the
        // message.
        var session = CreateSession(
        [
            0x15, 1, 0x00, 0x4B, 0x81, 0x10, 0x4B, 0, 2,
            0x81, 0x20, 0x4B, 0x81, 0x30, 0x4B,
        ]);
        session.Memory.WriteString(0x4B10, "PICK");
        session.Memory.WriteString(0x4B20, "ONE");
        session.Memory.WriteString(0x4B30, "TWO");

        new EclVirtualMachine(new FixedRandom(1)).Execute(session);

        Assert.Equal(["ONE", "TWO", ""], session.StringSlots.Take(3));
    }

    /// <summary>
    /// ENCOUNTER with result address $7F79, numbers for its other
    /// arguments, and messages 10-12 numeric (0, 0, 0) when asked.
    /// </summary>
    private static byte[] Encounter(bool numericMessages)
    {
        var code = new List<byte> { 0x29 };
        for (byte index = 1; index <= 14; index++)
        {
            code.AddRange(
                index == 4 ? [1, 0x79, 0x7F] :
                index is >= 10 and <= 12 && numericMessages ? [0, 0] :
                [0, index]);
        }
        return code.ToArray();
    }

    [Fact]
    public void WhoAsksWithItsString()
    {
        // eclvm.pas:EclWho, lines 1640-1642: its string argument fills
        // gbStrings entry 1, the query.
        var session = CreateSession([0x39, 0x81, 0x10, 0x4B]);
        session.Memory.WriteString(0x4B10, "WHO WILL TRY?");

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(EclEventKind.SelectCharacter, result.Event?.Kind);
        Assert.Equal("WHO WILL TRY?", result.Event?.Text);
    }

    [Fact]
    public void WhoWithANumberAsksWithTheStringAnEarlierCommandLeft()
    {
        // Line 1642 reads gbStrings[1] whatever the operand type; the
        // number leaves the PRINT's string there (eclmenu.pas:LoadEclVars,
        // lines 223-237).
        var session = CreateSession(
            [0x11, 0x81, 0x10, 0x4B, 0x39, 0, 5]);
        session.Memory.WriteString(0x4B10, "EARLIER");
        var machine = new EclVirtualMachine(new FixedRandom(1));
        machine.Execute(session);

        var result = machine.Execute(session);

        Assert.Equal(EclEventKind.SelectCharacter, result.Event?.Kind);
        Assert.Equal("EARLIER", result.Event?.Text);
    }

    [Fact]
    public void WhoWithANumberAsAFirstCommandAsksWithNothing()
    {
        // gbStrings starts empty (a zeroed global).
        var session = CreateSession([0x39, 1, 0x10, 0x4B]);

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(string.Empty, result.Event?.Text);
    }

    [Fact]
    public void ParlayTakesRawAddressAndResolvedValues()
    {
        // eclvm.pas:EclParlay, lines 1428-1434: arguments 1-5 through
        // GetEclVar (line 1431), argument 6 the raw operand word
        // (line 1434), and the fixed attitude menu after a ' ' query.
        var session = CreateSession(
        [
            0x2C,
            0, 7,
            1, 0x10, 0x4B,
            2, 0x34, 0x12,
            0, 0,
            0, 9,
            1, 0x79, 0x7F,
        ]);
        session.Memory.WriteWord(0x4B10, 0x0105);
        session.Memory.WriteWord(0x7F79, 99);

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(EclEventKind.Parlay, result.Event?.Kind);
        Assert.Equal((ushort)0x7F79, result.Event?.DestinationAddress);
        Assert.Equal(" ", result.Event?.Text);
        Assert.Equal(
            ["HAUGHTY", "SLY", "NICE", "MEEK", "ABUSIVE"],
            result.Event?.Options);
        Assert.Equal(
            new ushort[] { 7, 0x0105, 0x1234, 0, 9 },
            result.Event?.Values);
    }

    [Fact]
    public void SingleChoiceHorizontalMenuUsesKeyboardContinueWording()
    {
        byte[] code =
        [
            0x2B,
            1, 0, 0x4B,
            0, 1,
            0x81, 0x10, 0x4B,
            0,
        ];
        var session = CreateSession(code);
        session.Memory.WriteString(
            0x4B10,
            "PRESS BUTTON OR RETURN TO CONTINUE.");

        var result = new EclVirtualMachine(new FixedRandom(1))
            .Execute(session);

        Assert.Equal(
            ["PRESS <ENTER>/<RETURN> TO CONTINUE"],
            result.Event?.Options);
    }

    [Fact]
    public void ProtectionTakesNoOperandsAndStopsWhereTheSourceHangs()
    {
        // eclvm.pas:EclProtection, lines 1828-1831: no operands, and eclIp
        // is not advanced, so the source runs $3C forever (SOURCE
        // DEFECT). The port stops with an error at the same address.
        var session = CreateSession([0x3C, 0x00]);
        var address = session.State.InstructionPointer;

        var error = Assert.Throws<InvalidOperationException>(
            () => new EclVirtualMachine(new FixedRandom(1)).Execute(session));

        Assert.Contains("PROTECTION", error.Message);
        Assert.Equal(address, session.State.InstructionPointer);
        Assert.Empty(new EclScriptCodec(KrynnEclOpcodes.Layout).Decode(
            session.Script,
            address).Operands);
    }

    [Fact]
    public void SurprisePreservesOriginalBothSidesOverride()
    {
        var session = CreateSession(
        [
            0x23, 0, 1, 0, 3, 0, 1, 0, 3,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal(EclEventKind.Surprise, result.Event?.Kind);
        Assert.Equal((ushort)2, result.Event?.Value);
    }

    [Theory]
    [InlineData(0x10, 0x2E, EclEventKind.RefreshMap)]
    [InlineData(0x03, 0xB2, EclEventKind.SoundEffect)]
    [InlineData(0x1E, 0xC0, EclEventKind.MoveForward)]
    [InlineData(0x18, 0xC0, EclEventKind.RefreshWall)]
    public void CallMapsKnownEngineAddressToEvent(
        byte low,
        byte high,
        EclEventKind kind)
    {
        var session = CreateSession(
        [
            0x2D, 2, low, high,
        ]);
        if (kind == EclEventKind.SoundEffect)
        {
            session.Memory.WriteWord(0x03DE, 10);
        }

        var result = new EclVirtualMachine(
            new FixedRandom(1)).Execute(session);

        Assert.Equal(kind, result.Event?.Kind);
        Assert.Equal(
            kind == EclEventKind.SoundEffect
                ? (ushort)10
                : null,
            result.Event?.Value);
    }

    private static EclSession CreateSession(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[Math.Max(0x30, headerLength + instructions.Length)];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
