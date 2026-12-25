using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclVirtualMachine
{
    private readonly bool[] comparison = new bool[6];
    private readonly IRandom random;

    public EclVirtualMachine(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public IReadOnlyList<bool> ComparisonFlags => comparison;
    public ushort DivisionRemainder { get; private set; }

    public EclExecutionResult Execute(EclSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.State.Stopped)
        {
            throw new InvalidOperationException("The ECL session is stopped.");
        }

        var instruction = session.Step();
        return instruction.Opcode switch
        {
            0x00 => Exit(session, instruction),
            0x01 => Jump(session, instruction),
            0x02 => Gosub(session, instruction),
            0x03 => Compare(instruction, session),
            0x04 => Arithmetic(instruction, session, 0x04),
            0x05 => Arithmetic(instruction, session, 0x05),
            0x06 => Arithmetic(instruction, session, 0x06),
            0x07 => Arithmetic(instruction, session, 0x07),
            0x08 => Random(instruction, session),
            0x09 => Save(instruction, session),
            0x0A => ValuesEvent(
                instruction,
                session,
                EclEventKind.LoadCharacter,
                1),
            0x0B => LoadMonster(instruction, session),
            0x0C => SetupMonster(instruction, session),
            0x0D => Event(instruction, EclEventKind.Approach),
            0x0E => Picture(instruction, session),
            0x0F => Input(instruction, EclEventKind.InputNumber),
            0x10 => Input(instruction, EclEventKind.InputString),
            0x11 => Print(instruction, session, clear: false),
            0x12 => Print(instruction, session, clear: true),
            0x13 => Return(session, instruction),
            0x14 => CompareAnd(instruction, session),
            0x15 => Menu(instruction, session, vertical: true),
            0x16 => Conditional(session, instruction, 0),
            0x17 => Conditional(session, instruction, 1),
            0x18 => Conditional(session, instruction, 2),
            0x19 => Conditional(session, instruction, 3),
            0x1A => Conditional(session, instruction, 4),
            0x1B => Conditional(session, instruction, 5),
            0x1C => Event(instruction, EclEventKind.ClearMonsters),
            0x1D => PartyAddressEvent(
                instruction,
                EclEventKind.PartyStrength,
                1),
            0x1E => CheckParty(instruction, session),
            0x20 => NewScript(instruction, session),
            0x21 => LoadFiles(instruction, session, pieces: false),
            0x22 => PartyAddressEvent(
                instruction,
                EclEventKind.PartySurprise,
                2),
            0x23 => Surprise(instruction, session),
            0x24 => Event(instruction, EclEventKind.Combat),
            0x25 => ComputedJump(instruction, session, gosub: false),
            0x26 => ComputedJump(instruction, session, gosub: true),
            0x27 => ValuesEvent(
                instruction,
                session,
                EclEventKind.Treasure,
                8),
            0x28 => ValuesEvent(
                instruction,
                session,
                EclEventKind.Rob,
                3),
            0x29 => Encounter(instruction, session),
            0x2A => GetTable(instruction, session),
            0x2B => Menu(instruction, session, vertical: false),
            0x2C => Parlay(instruction, session),
            0x2D => Call(instruction, session),
            0x2E => ValuesEvent(
                instruction,
                session,
                EclEventKind.Damage,
                5),
            0x2F => AndOr(instruction, session, and: true),
            0x30 => AndOr(instruction, session, and: false),
            0x31 => Event(instruction, EclEventKind.SpriteOff),
            0x32 => ValuesEvent(
                instruction,
                session,
                EclEventKind.FindItem,
                1),
            0x33 => Event(instruction, EclEventKind.PrintReturn),
            0x34 => Clock(instruction, session),
            0x35 => SaveTable(instruction, session),
            0x36 => ValuesEvent(
                instruction,
                session,
                EclEventKind.AddNpc,
                2),
            0x37 => LoadFiles(instruction, session, pieces: true),
            0x38 => ValuesEvent(
                instruction,
                session,
                EclEventKind.ProgramMenu,
                1),
            0x39 => SelectCharacter(instruction, session),
            0x3A => Event(instruction, EclEventKind.Delay),
            0x3B => FindMemorizedSpell(instruction, session),
            0x3C => Protection(instruction, session),
            0x3D => Event(instruction, EclEventKind.ClearBox),
            0x3E => Event(instruction, EclEventKind.DumpCharacter),
            0x3F => ValuesEvent(
                instruction,
                session,
                EclEventKind.FindSpecial,
                1),
            0x40 => ValuesEvent(
                instruction,
                session,
                EclEventKind.DestroyItems,
                1),
            0x41 => ValuesEvent(
                instruction,
                session,
                EclEventKind.AwardExperience,
                2),
            _ => throw new NotSupportedException(
                $"ECL opcode 0x{instruction.Opcode:X2} is not implemented."),
        };
    }

    private static bool IsString(EclOperand operand) =>
        operand.Kind is
            EclOperandKind.InlineString or
            EclOperandKind.StringAddress;

    public ushort ResolveOperand(
        EclSession session,
        EclOperand operand)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(operand);
        return operand.Kind switch
        {
            EclOperandKind.ByteLiteral or EclOperandKind.WordLiteral =>
                operand.Value,
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress =>
                session.Memory.ReadWord(operand.Value),
            _ => throw new NotSupportedException(
                $"ECL operand kind 0x{(byte)operand.Kind:X2} is not resolved numerically."),
        };
    }

    public void SetComparisonResult(bool equal)
    {
        Array.Fill(comparison, false);
        comparison[equal ? 0 : 1] = true;
    }

    private EclExecutionResult FindMemorizedSpell(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 3);
        return Event(
            instruction,
            EclEventKind.FindMemorizedSpell,
            values:
            [
                ResolveOperand(session, instruction.Operands[0]),
                RequireWord(instruction, 1),
                RequireWord(instruction, 2),
            ]);
    }

    /// <summary>
    /// PROTECTION (eclvm.pas:EclProtection, lines 1828-1831).
    /// </summary>
    // SOURCE DEFECT: eclvm.pas:EclProtection, lines 1828-1831 is empty: it
    // reads no operands and does not advance GDVars.eclIp, so the
    // interpreter dispatches the same $3C again forever and the game
    // hangs. The port does not advance either, but C# requires stopping
    // rather than spinning without end, so it ends the script with an
    // error. The skip table disagrees: eclmenu.pas:SkipEclCmd, lines
    // 1079-1081 passes over one argument for $3C, as if the command took
    // one; EclSession.SkipCommand keeps that table. No shipped script
    // reaches PROTECTION (read-only scan of ECL1-3: no $3C decodes as an
    // instruction).
    private static EclExecutionResult Protection(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 0);
        // eclIp stays on the $3C, as in the source.
        session.State.SetInstructionPointer(instruction.Address);
        throw new InvalidOperationException(
            "ECL PROTECTION ($3C) never advances in the original game, " +
            "which hangs there; the script was stopped.");
    }

    private EclExecutionResult Exit(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.Stop();
        session.State.ClearReturnStack();
        return new(instruction, true);
    }

    private EclExecutionResult Jump(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.SetInstructionPointer(RequireWord(instruction, 0));
        return new(instruction, false);
    }

    private EclExecutionResult Gosub(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.PushReturn(session.State.InstructionPointer);
        session.State.SetInstructionPointer(RequireWord(instruction, 0));
        return new(instruction, false);
    }

    private static EclExecutionResult Return(
        EclSession session,
        EclInstruction instruction)
    {
        if (session.State.ReturnDepth == 0)
        {
            session.State.Stop();
        }
        else
        {
            session.State.PopReturn();
        }

        return new(instruction, session.State.Stopped);
    }

    private EclExecutionResult Compare(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var leftIsString = IsString(instruction.Operands[0]);
        var rightIsString = IsString(instruction.Operands[1]);
        if (leftIsString || rightIsString)
        {
            // eclvm.pas:EclCompare, lines 102-105 compare gbStrings 1 and 2
            // when either argument is a string. LoadEclVars (eclmenu.pas,
            // lines 223-237) puts the strings there in order, so with one
            // string argument, on either side, it is entry 1 and entry 2
            // is what an earlier command left.
            var comparisonResult = StringComparer.Ordinal.Compare(
                session.StringSlots[0],
                session.StringSlots[1]);
            SetComparison(
                comparisonResult == 0,
                comparisonResult != 0,
                comparisonResult < 0,
                comparisonResult > 0,
                comparisonResult <= 0,
                comparisonResult >= 0);
            return new(instruction, false);
        }

        SetComparison(
            ResolveOperand(session, instruction.Operands[0]),
            ResolveOperand(session, instruction.Operands[1]));
        return new(instruction, false);
    }

    private EclExecutionResult CompareAnd(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 4);
        var equal =
            ResolveOperand(session, instruction.Operands[0]) ==
            ResolveOperand(session, instruction.Operands[1]) &&
            ResolveOperand(session, instruction.Operands[2]) ==
            ResolveOperand(session, instruction.Operands[3]);
        Array.Fill(comparison, false);
        comparison[equal ? 0 : 1] = true;
        return new(instruction, false);
    }

    private EclExecutionResult Arithmetic(
        EclInstruction instruction,
        EclSession session,
        byte opcode)
    {
        RequireCount(instruction, 3);
        var left = ResolveOperand(session, instruction.Operands[0]);
        var right = ResolveOperand(session, instruction.Operands[1]);
        var address = RequireWord(instruction, 2);
        ushort result;
        if (opcode == 0x06)
        {
            if (right == 0)
            {
                throw new DivideByZeroException("ECL division by zero.");
            }

            result = checked((ushort)(left / right));
            DivisionRemainder = checked((ushort)(left % right));
            // eclvm.pas:EclArithmetic, line 132: the remainder goes to the
            // zone-1 divRem word (types.pas:550, $7F3F), where scripts such
            // as the vault's View Balance read it.
            session.Memory.WriteWord(
                KrynnZone1Registers.DivisionRemainder,
                DivisionRemainder);
        }
        else
        {
            // eclvm.pas:EclArithmetic, lines 127-135: a Word result, which
            // wraps (range and overflow checks are off).
            result = opcode switch
            {
                0x04 => unchecked((ushort)(left + right)),
                0x05 => unchecked((ushort)(right - left)),
                0x07 => unchecked((ushort)(left * right)),
                _ => throw new InvalidOperationException(),
            };
        }

        session.Memory.WriteWord(address, result);
        return new(instruction, false, true, address, result);
    }

    private EclExecutionResult Random(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var maximum = ResolveOperand(session, instruction.Operands[0]);
        var upper = maximum < 255 ? maximum : 254;
        var value = checked((ushort)random.Next(0, upper));
        var address = RequireWord(instruction, 1);
        session.Memory.WriteWord(address, value);
        return new(instruction, false, true, address, value);
    }

    private EclExecutionResult Save(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var source = instruction.Operands[0];
        var address = instruction.Operands[1].Kind switch
        {
            EclOperandKind.WordLiteral or
            EclOperandKind.WordAddress or
            EclOperandKind.ByteAddress or
            EclOperandKind.StringAddress =>
                instruction.Operands[1].Value,
            _ => throw new InvalidDataException(
                "ECL SAVE destination is not a word address."),
        };
        if (source.Kind is
            EclOperandKind.InlineString or
            EclOperandKind.StringAddress)
        {
            var text = source.Kind == EclOperandKind.InlineString
                ? source.Text ?? throw new InvalidDataException(
                    "ECL SAVE inline string has no decoded text.")
                : session.Memory.ReadString(source.Value);
            session.Memory.WriteString(address, text);
            return new(instruction, false);
        }

        var value = ResolveOperand(session, source);
        session.Memory.WriteWord(address, value);
        return new(instruction, false, true, address, value);
    }

    private EclExecutionResult AndOr(
        EclInstruction instruction,
        EclSession session,
        bool and)
    {
        RequireCount(instruction, 3);
        var result = checked((byte)(
            and
                ? ResolveOperand(session, instruction.Operands[0]) &
                  ResolveOperand(session, instruction.Operands[1])
                : ResolveOperand(session, instruction.Operands[0]) |
                  ResolveOperand(session, instruction.Operands[1])));
        SetComparison(0, result);
        var address = RequireWord(instruction, 2);
        session.Memory.WriteWord(address, result);
        return new(instruction, false, true, address, result);
    }

    private EclExecutionResult GetTable(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 3);
        var address = CheckedAddress(
            RequireWord(instruction, 0) +
            ResolveOperand(session, instruction.Operands[1]));
        var destination = RequireWord(instruction, 2);
        var value = session.Memory.ReadWord(address);
        session.Memory.WriteWord(destination, value);
        return new(instruction, false, true, destination, value);
    }

    private EclExecutionResult SaveTable(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 3);
        var value = ResolveOperand(session, instruction.Operands[0]);
        var address = CheckedAddress(
            RequireWord(instruction, 1) +
            ResolveOperand(session, instruction.Operands[2]));
        session.Memory.WriteWord(address, value);
        return new(instruction, false, true, address, value);
    }

    private EclExecutionResult Clock(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var amount = checked((ushort)ResolveOperand(
            session,
            instruction.Operands[0]));
        var unitValue = ResolveOperand(session, instruction.Operands[1]);
        // SOURCE DEFECT: eclvm.pas:1596-1598 passes any unit byte to
        // AdvanceTime, which indexes the seven-word clock and unitScale with
        // it (gametime.pas:113, 204); a unit above 6 reads and writes past
        // them. C# cannot reproduce that out-of-range access, so the unit
        // is rejected.
        if (!Enum.IsDefined(typeof(GameClockUnit), (byte)unitValue))
        {
            throw new InvalidDataException(
                $"ECL clock unit {unitValue} is invalid.");
        }

        return new(
            instruction,
            false,
            ClockAmount: amount,
            ClockUnit: (GameClockUnit)unitValue);
    }

    private EclExecutionResult Picture(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 1);
        var pictureId = RequireByteOperand(session, instruction, 0);
        return Event(instruction, EclEventKind.Picture, pictureId);
    }

    private EclExecutionResult Input(
        EclInstruction instruction,
        EclEventKind kind)
    {
        RequireCount(instruction, 2);
        var address = RequireWord(instruction, 1);
        return Event(
            instruction,
            kind,
            destinationAddress: address,
            maximumLength: kind == EclEventKind.InputString ? 40 : null);
    }

    private EclExecutionResult LoadMonster(
        EclInstruction instruction,
        EclSession session)
    {
        return ValuesEvent(
            instruction,
            session,
            EclEventKind.LoadMonster,
            3);
    }

    private EclExecutionResult NewScript(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 1);
        var scriptId = RequireByteOperand(session, instruction, 0);
        session.State.Stop();
        return new(
            instruction,
            true,
            Event: new(EclEventKind.NewScript, scriptId));
    }

    // SOURCE DEFECT: eclvm.pas:877-912 stores the result at an address outside the script memory banks, so it is lost and no
    // script surprises anyone; the last test also replaces the both-sides result 3 with 2.
    // DECIDED (user, 2026-12-25): the port keeps the result as the zone's surprise mask, so the surprised side loses 6
    // initiative in the first round (cbtacts.pas:232), as the scripts intend.
    private EclExecutionResult Surprise(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 4);
        var values = instruction.Operands
            .Select(operand => ResolveOperand(session, operand))
            .ToArray();
        var needA = values[3] + 2 - values[0];
        var needB = values[1] + 2 - values[2];
        var rollA = random.Next(1, 6);
        var rollB = random.Next(1, 6);
        var result = 0;
        if (rollA <= needA)
        {
            result = rollB <= needB ? 3 : 1;
        }

        if (rollB <= needB)
        {
            result = 2;
        }

        return Event(
            instruction,
            EclEventKind.Surprise,
            checked((ushort)result));
    }

    private EclExecutionResult SetupMonster(
        EclInstruction instruction,
        EclSession session)
    {
        return ValuesEvent(
            instruction,
            session,
            EclEventKind.SetupMonster,
            3);
    }

    private EclExecutionResult LoadFiles(
        EclInstruction instruction,
        EclSession session,
        bool pieces)
    {
        return ValuesEvent(
            instruction,
            session,
            pieces ? EclEventKind.LoadPieces : EclEventKind.LoadFiles,
            3);
    }

    private EclExecutionResult ValuesEvent(
        EclInstruction instruction,
        EclSession session,
        EclEventKind kind,
        int count)
    {
        RequireCount(instruction, count);
        var values = instruction.Operands
            .Select(operand => ResolveOperand(session, operand))
            .ToArray();
        return Event(instruction, kind, values: values);
    }

    /// <summary>
    /// ENCOUNTER MENU (eclvm.pas:EclEncounter, lines 1260-1268). Values
    /// carries, in order, the monster sprite (argument 1), the wanted
    /// distance (2), the monster picture (3), the reactions to Combat, Wait,
    /// Flee, Advance and Parlay (5-9), the party's flee movement (13) and the
    /// monsters' flee movement (14). Argument 4 is the result address, taken
    /// raw (line 1264, CombineBytesToWord of the operand bytes), and
    /// arguments 10-12 are the messages for distances 0, 1 and 2
    /// (line 1266, gbStrings 1-3).
    /// </summary>
    private EclExecutionResult Encounter(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 14);
        var address = RequireWord(instruction, 3);
        // eclvm.pas:EclEncounter, line 1266 copies gbStrings 1-3 whatever
        // the argument types. eclmenu.pas:LoadEclVars, lines 223-237, fills
        // them with the command's string arguments in order, wherever they
        // are, so a non-string in arguments 10-12 leaves an earlier
        // command's string in its entry, or lets a later string move up.
        // The only ENCOUNTER in the shipped scripts (ECL1 #33) has three
        // inline strings there.
        var messages = session.StringSlots.Take(3).ToArray();
        var values = Enumerable.Range(0, 14)
            .Where(index => index is not (3 or 9 or 10 or 11))
            .Select(index => ResolveOperand(
                session,
                instruction.Operands[index]))
            .ToArray();
        return Event(
            instruction,
            EclEventKind.EncounterMenu,
            destinationAddress: address,
            options: messages,
            values: values);
    }

    /// <summary>
    /// PARLAY (eclvm.pas:EclParlay, lines 1428-1437). Values carries the
    /// values for Haughty, Sly, Nice, Meek and Abusive (arguments 1-5,
    /// GetEclVar, line 1431); argument 6 is the result address, taken raw
    /// (line 1434, CombineBytesToWord of the operand bytes). Text is the
    /// query and Options the menu (lines 1429 and 1432).
    /// </summary>
    private EclExecutionResult Parlay(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 6);
        var address = RequireWord(instruction, 5);
        var values = instruction.Operands
            .Take(EclParlayMenu.AttitudeCount)
            .Select(operand => ResolveOperand(session, operand))
            .ToArray();
        return Event(
            instruction,
            EclEventKind.Parlay,
            destinationAddress: address,
            text: EclParlayMenu.Query,
            options: EclParlayMenu.Attitudes,
            values: values);
    }

    private EclExecutionResult PartyAddressEvent(
        EclInstruction instruction,
        EclEventKind kind,
        int count)
    {
        RequireCount(instruction, count);
        var addresses = Enumerable.Range(0, count)
            .Select(index => RequireWord(instruction, index))
            .ToArray();
        return Event(instruction, kind, values: addresses);
    }

    private EclExecutionResult CheckParty(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 6);
        var attribute = instruction.Operands[0].Kind ==
            EclOperandKind.WordAddress
            ? instruction.Operands[0].Value
            : ResolveOperand(session, instruction.Operands[0]);
        var effect = ResolveOperand(session, instruction.Operands[1]);
        var addresses = Enumerable.Range(2, 4)
            .Select(index => RequireWord(instruction, index))
            .ToArray();
        return Event(
            instruction,
            EclEventKind.CheckParty,
            values: [attribute, effect, .. addresses]);
    }

    private EclExecutionResult Call(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 1);
        var address = RequireWord(instruction, 0);
        var kind = (ushort)(address - 0x7FFF) switch
        {
            0xAE11 => EclEventKind.RefreshMap,
            0x3204 => EclEventKind.SoundEffect,
            0x401F => EclEventKind.MoveForward,
            0x4019 => EclEventKind.RefreshWall,
            0xE804 => EclEventKind.AdvancePictureFrame,
            _ => throw new NotSupportedException(
                $"ECL call address 0x{address:X4} is not implemented."),
        };
        return Event(
            instruction,
            kind,
            kind == EclEventKind.SoundEffect
                ? session.Memory.SoundEffect
                : null);
    }

    private EclExecutionResult Print(
        EclInstruction instruction,
        EclSession session,
        bool clear)
    {
        RequireCount(instruction, 1);
        var operand = instruction.Operands[0];
        var text = operand.Kind is EclOperandKind.InlineString or EclOperandKind.StringAddress
            ? ResolveString(session, operand)
            : ResolveOperand(session, operand).ToString();
        // eclvm.pas:EclPrint, line 418: a number is printed from gbStrings
        // entry 1, which keeps it.
        session.SetStringSlot(1, text);
        return Event(
            instruction,
            EclEventKind.Print,
            text: text,
            clear: clear);
    }

    /// <summary>
    /// WHO (eclvm.pas:EclWho, lines 1640-1643): Text is the query.
    /// </summary>
    private EclExecutionResult SelectCharacter(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 1);
        // eclvm.pas:EclWho, line 1642 asks with gbStrings[1] whatever the
        // operand type; a non-string operand leaves an earlier command's
        // string there (eclmenu.pas:LoadEclVars, lines 223-237). The eight
        // WHOs in the shipped scripts all have inline strings.
        return Event(
            instruction,
            EclEventKind.SelectCharacter,
            text: session.StringSlots[0]);
    }

    private EclExecutionResult Menu(
        EclInstruction instruction,
        EclSession session,
        bool vertical)
    {
        RequireCountAtLeast(instruction, vertical ? 3 : 2);
        var count = RequireByteOperand(
            session,
            instruction,
            vertical ? 2 : 1);
        var prefixCount = vertical ? 3 : 2;
        RequireCount(instruction, prefixCount + count);
        var options = instruction.Operands
            .Skip(prefixCount)
            .Select(operand => ResolveString(session, operand))
            .ToArray();
        if (options.Length == 1 &&
            options[0].Equals(
                "PRESS BUTTON OR RETURN TO CONTINUE.",
                StringComparison.OrdinalIgnoreCase))
        {
            options[0] = "PRESS <ENTER>/<RETURN> TO CONTINUE";
            if (!vertical)
            {
                // eclvm.pas:EclHMenu, lines 675-676 rewrite gbStrings
                // entry 1 itself.
                session.SetStringSlot(1, options[0]);
            }
        }
        return Event(
            instruction,
            vertical ? EclEventKind.VerticalMenu : EclEventKind.HorizontalMenu,
            destinationAddress: RequireWord(instruction, 0),
            text: vertical
                ? ResolveString(session, instruction.Operands[1])
                : null,
            options: options);
    }

    private static string ResolveString(
        EclSession session,
        EclOperand operand)
    {
        return operand.Kind switch
        {
            EclOperandKind.InlineString =>
                operand.Text ?? throw new InvalidDataException(
                    "ECL inline string operand has no decoded text."),
            EclOperandKind.StringAddress =>
                session.Memory.ReadString(operand.Value),
            _ => throw new InvalidDataException(
                $"ECL operand type 0x{(byte)operand.Kind:X2} is not a string."),
        };
    }

    private EclExecutionResult ComputedJump(
        EclInstruction instruction,
        EclSession session,
        bool gosub)
    {
        RequireCountAtLeast(instruction, 2);
        var selector = RequireByteOperand(session, instruction, 0);
        var count = RequireByteOperand(session, instruction, 1);
        RequireCount(instruction, count + 2);
        if (selector >= count)
        {
            return new(instruction, false);
        }

        var target = RequireWord(instruction, selector + 2);
        if (gosub)
        {
            session.State.PushReturn(session.State.InstructionPointer);
        }

        session.State.SetInstructionPointer(target);
        return new(instruction, false);
    }

    private EclExecutionResult Conditional(
        EclSession session,
        EclInstruction instruction,
        int comparisonIndex)
    {
        // eclvm.pas:EclIf, lines 462-470: a clear flag skips the next
        // command as SkipEclCmd measures it.
        if (!comparison[comparisonIndex])
        {
            session.SkipCommand();
        }

        return new(instruction, false);
    }

    private void SetComparison(int left, int right)
    {
        SetComparison(
            left == right,
            left != right,
            left < right,
            left > right,
            left <= right,
            left >= right);
    }

    private void SetComparison(
        bool equal,
        bool notEqual,
        bool less,
        bool greater,
        bool lessOrEqual,
        bool greaterOrEqual)
    {
        comparison[0] = equal;
        comparison[1] = notEqual;
        comparison[2] = less;
        comparison[3] = greater;
        comparison[4] = lessOrEqual;
        comparison[5] = greaterOrEqual;
    }

    private static ushort RequireWord(
        EclInstruction instruction,
        int index)
    {
        if (index < 0 || index >= instruction.Operands.Count)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{instruction.Opcode:X2} lacks operand {index + 1}.");
        }

        // eclmenu.pas:LoadEclVars, lines 219-222, gives types 1, 2 and 3
        // a high byte, and every address-taking command joins the two bytes
        // with CombineBytesToWord whatever the type (for example
        // eclvm.pas:EclSave, line 162). The vault (ECL1 #17) writes to
        // type-3 addresses such as $7BAE.
        return instruction.Operands[index].Kind switch
        {
            EclOperandKind.WordLiteral or
            EclOperandKind.WordAddress or
            EclOperandKind.ByteAddress =>
                instruction.Operands[index].Value,
            _ => throw new InvalidDataException(
                $"ECL operand {index + 1} is not a word address/value."),
        };
    }

    private static void RequireCount(
        EclInstruction instruction,
        int count)
    {
        if (instruction.Operands.Count != count)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{instruction.Opcode:X2} requires {count} operands.");
        }
    }

    private static EclExecutionResult Event(
        EclInstruction instruction,
        EclEventKind kind,
        ushort? value = null,
        ushort? destinationAddress = null,
        int? maximumLength = null,
        string? text = null,
        IReadOnlyList<string>? options = null,
        bool clear = false,
        IReadOnlyList<ushort>? values = null)
    {
        var expectedCount = kind switch
        {
            EclEventKind.Picture => 1,
            EclEventKind.InputNumber or EclEventKind.InputString => 2,
            EclEventKind.Print or EclEventKind.SelectCharacter => 1,
            EclEventKind.LoadMonster or
            EclEventKind.SetupMonster or
            EclEventKind.LoadFiles or
            EclEventKind.LoadPieces => 3,
            EclEventKind.PartyStrength => 1,
            EclEventKind.CheckParty => 6,
            EclEventKind.PartySurprise => 2,
            EclEventKind.LoadCharacter or
            EclEventKind.FindItem or
            EclEventKind.FindSpecial or
            EclEventKind.DestroyItems => 1,
            EclEventKind.AddNpc or
            EclEventKind.AwardExperience => 2,
            EclEventKind.Damage => 5,
            EclEventKind.FindMemorizedSpell => 3,
            EclEventKind.Treasure => 8,
            EclEventKind.ProgramMenu => 1,
            EclEventKind.Rob => 3,
            EclEventKind.EncounterMenu => 14,
            EclEventKind.Parlay => 6,
            EclEventKind.Surprise => 4,
            EclEventKind.RefreshMap or
            EclEventKind.MoveForward or
            EclEventKind.RefreshWall or
            EclEventKind.AdvancePictureFrame or
            EclEventKind.SoundEffect => 1,
            EclEventKind.VerticalMenu or EclEventKind.HorizontalMenu =>
                instruction.Operands.Count,
            _ => 0,
        };
        RequireCount(instruction, expectedCount);
        return new(
            instruction,
            false,
            Event: new(
                kind,
                value,
                destinationAddress,
                maximumLength,
                text,
                options,
                clear,
                values));
    }

    private static void RequireCountAtLeast(
        EclInstruction instruction,
        int count)
    {
        if (instruction.Operands.Count < count)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{instruction.Opcode:X2} requires at least {count} operands.");
        }
    }

    private byte RequireByteOperand(
        EclSession session,
        EclInstruction instruction,
        int index)
    {
        var value = ResolveOperand(session, instruction.Operands[index]);
        if (value > byte.MaxValue)
        {
            throw new InvalidDataException(
                $"ECL operand {index + 1} must be at most 255.");
        }

        return (byte)value;
    }

    private static ushort CheckedAddress(int address)
    {
        if (address is < ushort.MinValue or > ushort.MaxValue)
        {
            throw new OverflowException("ECL table address overflowed 16 bits.");
        }

        return (ushort)address;
    }
}
