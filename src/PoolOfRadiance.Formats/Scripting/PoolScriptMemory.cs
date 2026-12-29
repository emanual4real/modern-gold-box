using ModernGoldBox.Formats;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>What a saved game keeps of a script (OVL17.PAS:622-625): the three blocks of words and the script's bytes.</summary>
public sealed record PoolScriptState(ushort[] Game, ushort[] Second, ushort[] Third, byte[] Code)
{
    /// <summary>Each block has its full size.</summary>
    public bool IsComplete =>
        Game is { Length: PoolScriptMemory.GameLength } && Second is { Length: PoolScriptMemory.SecondLength } &&
        Third is { Length: PoolScriptMemory.ThirdLength } && Code is { Length: PoolScriptMemory.CodeLength };
}

/// <summary>
/// The addresses a Pool of Radiance script reads and writes (OVL07.PAS:MemRegion, ReadVmWord and WriteVmWord): three blocks of
/// words, the bytes of the loaded script, and the party's place on the map. A word block holds one word at each address.
/// </summary>
// Unimplemented: of the selected character's fields (OVL07.PAS:GetCharacterVar and SetCharacterVar, 373-515): the memorized
// spells a write at $20 to $70 changes, the byte at $B8, the monster experience at $F7 and $F9, and the status, side and
// quick fight a write at $100 and $10C sets; nor the wall sets a write at $322 to $326 loads. Those addresses are plain
// words.
public sealed class PoolScriptMemory : IScriptMemory
{
    private const ushort GameVariables = 0x4900;
    private const ushort SecondVariables = 0x6B00;
    private const ushort ThirdVariables = 0x9700;
    // OVL20.PAS:85, GameClockWord: the seven parts of the clock.
    private const ushort ClockAddress = 0x49C6;
    // OVL07.PAS:440 and 500: the second block's word $312 is the tile set, the number of the archives an area is in.
    private const ushort TileSetAddress = 0x6E12;
    // OVL16.PAS:187: a new game is in tile set 3, New Phlan's.
    private const byte FirstTileSet = 3;
    internal const int GameLength = 0x400, SecondLength = 0x400, ThirdLength = 0x200, CodeLength = 0x1E00;

    private readonly ushort[] game = new ushort[GameLength];
    private readonly ushort[] second = new ushort[SecondLength];
    private readonly ushort[] third = new ushort[ThirdLength];
    private readonly byte[] code = new byte[CodeLength];

    private const ushort PartySizeAddress = 0x6E3E;

    public int Column { get; set; }
    public int Row { get; set; }
    public MapFacing Facing { get; set; }
    public byte WallAhead { get; set; }
    public byte Event { get; set; }

    public byte TileSet { get; set; } = FirstTileSet;

    /// <summary>The party, whose selected member is behind $6B00 to $6EFF; null leaves those plain words.</summary>
    public IPoolScriptParty? Party { get; set; }

    // OVL07.PAS:SetCharacterVar and ReadVmString: a script has written 0 to the selected member's $100 and to its name, which
    // lets the select-character command remove it.
    internal bool ActiveCleared { get; set; }

    internal bool NameCleared { get; set; }

    internal PoolCharacter? Character =>
        Monster ?? Member;

    /// <summary>A monster the select-character command chose, which is then behind $6B00 in place of a member.</summary>
    internal PoolCharacter? Monster { get; set; }

    private PoolCharacter? Member =>
        Party is { } party && party.Selected >= 0 && party.Selected < party.Members.Count ? party.Members[party.Selected] : null;

    /// <summary>A script moved or turned the party (OVL07.PAS:550-578); the host clears it when it has drawn the view.</summary>
    public bool PartyMoved { get; set; }

    /// <summary>The loaded script, which it can write to.</summary>
    public ReadOnlyMemory<byte> Code => code;

    public ushort this[ushort address]
    {
        get => Read(address, EclOperandKind.WordAddress);
        set => Write(address, value, EclOperandKind.WordAddress);
    }

    /// <summary>Replaces the script (OVL07.PAS:LoadEcl, 182-200).</summary>
    public void LoadCode(ReadOnlySpan<byte> script)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(script.Length, CodeLength, nameof(script));
        Array.Clear(code);
        script.CopyTo(code);
    }

    /// <summary>Puts the game clock in its words.</summary>
    public void SetClock(IReadOnlyList<long> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        for (var part = 0; part < parts.Count; part++)
        {
            this[(ushort)(ClockAddress + part)] = (ushort)parts[part];
        }
    }

    /// <summary>A copy of what a saved game keeps.</summary>
    public PoolScriptState Snapshot()
    {
        // OVL17.PAS:737: the tile set is stored in its word before the blocks are written.
        ushort[] words = [.. second];
        words[TileSetAddress - SecondVariables] = TileSet;
        return new([.. game], words, [.. third], [.. code]);
    }

    /// <summary>Puts a saved game's blocks and script back (OVL17.PAS:622-625).</summary>
    /// <exception cref="InvalidDataException">A block is not of its size.</exception>
    public void Restore(PoolScriptState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.IsComplete)
        {
            throw new InvalidDataException("The saved script variables are not complete.");
        }
        state.Game.CopyTo(game, 0);
        state.Second.CopyTo(second, 0);
        state.Third.CopyTo(third, 0);
        state.Code.CopyTo(code, 0);
        // A save from before the tile set was kept holds 0.
        var saved = (byte)second[TileSetAddress - SecondVariables];
        TileSet = saved == 0 ? FirstTileSet : saved;
    }

    /// <summary>Zeroes the blocks and the script, as in a game not yet played.</summary>
    public void Clear()
    {
        Array.Clear(game);
        Array.Clear(second);
        Array.Clear(third);
        Array.Clear(code);
        TileSet = FirstTileSet;
    }

    // SOURCE DEFECT: OVL07.PAS:597-638 (ReadVmWord) leaves the result unassigned for an address it does not know; C# has to
    // give a value, and gives 0.
    // Unimplemented: the engine's words at $B1, $FB and $FC, which read 0.
    public ushort Read(ushort address, EclOperandKind kind) => address switch
    {
        TileSetAddress => TileSet,
        // OVL17.PAS:580: word 830 of the second block counts the party.
        PartySizeAddress when Party is { } party => (ushort)party.Members.Count,
        >= SecondVariables and < SecondVariables + SecondLength when CharacterWord(address - SecondVariables) is { } word => word,
        _ when Words(address, out var block, out var index) => block[index],
        >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength => code[address - PoolOfRadianceEcl.CodeBase],
        0x033D => (ushort)Facing,
        0xC04B => (ushort)(short)Column,
        0xC04C => (ushort)(short)Row,
        0xC04D => (ushort)((int)Facing / 2),
        0xC04E => WallAhead,
        0xC04F => Event,
        _ => 0,
    };

    /// <summary>OVL07.PAS:544: the sound a script chose at $3DE, for its sound command.</summary>
    public ushort SoundCode { get; private set; }

    // Unimplemented: the words at $B8 and $B9 and the view codes at $C059 and $C05F (OVL07.PAS:538-590); the writes are
    // dropped.
    public void Write(ushort address, ushort value, EclOperandKind kind)
    {
        if (Words(address, out var block, out var index))
        {
            block[index] = value;
            if (ReferenceEquals(block, second))
            {
                if (address == TileSetAddress)
                {
                    TileSet = (byte)value;
                }
                SetCharacterWord(index, value);
            }
            return;
        }
        switch (address)
        {
            case >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength:
                code[address - PoolOfRadianceEcl.CodeBase] = (byte)value;
                break;
            case 0x3DE:
                SoundCode = value;
                break;
            case 0xC04B:
                Column = (sbyte)value;
                PartyMoved = true;
                break;
            case 0xC04C:
                Row = (sbyte)value;
                PartyMoved = true;
                break;
            case 0xC04D:
                // A quarter turn, taken modulo 4.
                Facing = (MapFacing)(value % 4 * 2);
                PartyMoved = true;
                break;
        }
    }

    /// <summary>The string at an address, a character in each word or byte up to a 0 (OVL07.PAS:ReadVmString, 741-780).</summary>
    public string ReadString(ushort address)
    {
        if (address == SecondVariables && Character is { } character)
        {
            return character.Name;
        }
        var text = new System.Text.StringBuilder();
        for (var at = address; IsStored(at) && text.Length < byte.MaxValue; at++)
        {
            var letter = (byte)Read(at, EclOperandKind.WordAddress);
            if (letter == 0)
            {
                break;
            }
            text.Append((char)letter);
        }
        return text.ToString();
    }

    /// <summary>Stores a string and its ending 0 (OVL07.PAS:WriteVmString, 641-679).</summary>
    // SOURCE DEFECT: OVL07.PAS:641-679 writes past the end of a block for a string that does not fit; the port stops there.
    public void WriteString(ushort address, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // OVL07.PAS:652: $6B00 is the selected member's name, up to 15 characters.
        if (address == SecondVariables && Character is { } character)
        {
            character.Name = text.Length > 15 ? text[..15] : text;
            return;
        }
        for (var index = 0; index <= text.Length; index++)
        {
            var at = (ushort)(address + index);
            if (!IsStored(at))
            {
                return;
            }
            Write(at, index < text.Length ? (byte)text[index] : (ushort)0, EclOperandKind.WordAddress);
        }
    }

    // OVL07.PAS:GetCharacterVar (373-441): the selected member's field, or null for a plain word.
    // SOURCE DEFECT: OVL07.PAS:420 leaves the result unassigned for $10D; the port reads the plain word.
    private ushort? CharacterWord(int offset)
    {
        if (Character is not { } character)
        {
            return null;
        }
        return offset switch
        {
            0x18 => character.Score(Ability.Constitution),
            0x9B => character.SavingThrows[1],
            0xA0 => character.HighestLevel,
            >= 0xA5 and <= 0xAC => character.ThiefSkills[offset - 0xA5],
            0xBB or 0xBD or 0xBF or 0xC1 or 0xC3 => character.Coins[(offset - 0xBB) / 2],
            0xD8 => (ushort)character.Alignment,
            0xB8 => character.Npc,
            0xF7 => character.ExperienceValue,
            0xF9 => character.ExperiencePerHitPoint,
            0x100 => (ushort)(character.Status is CreatureStatus.Okay or CreatureStatus.Animated ? 1 : 0x80),
            0x10C => (ushort)(character.Side == 1 ? 0x81 : character.QuickFight ? 0x80 : 0),
            0x11B => character.Combat.Movement,
            0x2B1 or 0x2B4 => (ushort)Party!.Selected,
            0x2CF => CharismaRules.Reaction(character.Score(Ability.Charisma)),
            _ => null,
        };
    }

    // OVL07.PAS:SetCharacterVar (446-515).
    private void SetCharacterWord(int offset, ushort value)
    {
        if (Character is not { } character)
        {
            return;
        }
        switch (offset)
        {
            case 0 when value == 0:
                NameCleared = true;
                break;
            case 0xBB or 0xBD or 0xBF or 0xC1 or 0xC3:
                character.Coins[(offset - 0xBB) / 2] = value;
                break;
            case 0x100 when value == 0:
                ActiveCleared = true;
                break;
            // Unimplemented: a value from $80 without $87 takes a standing member out of play without a status.
            case 0x100 when value == 0x87:
                character.Status = CreatureStatus.Stoned;
                break;
            // SOURCE DEFECT: OVL07.PAS:453-457 writes $6B20 to $6B70 as spell slots 1 to 81, past the 21 there are; the
            // port drops the writes past them.
            case >= 0x20 and <= 0x70 when offset - 0x1F < PoolCharacter.MemorizedSlotCount:
                character.MemorizedSpells[offset - 0x1F] = new((byte)(value & 0x7F), (value & 0x80) != 0);
                break;
            case 0xB8:
                character.Npc = (byte)(value > 0xB2 ? value - 0x32 : value);
                break;
            case 0xF7:
                character.ExperienceValue = value;
                break;
            case 0xF9:
                character.ExperiencePerHitPoint = (byte)value;
                break;
            case 0x10C when value is 0 or 0x80 or 0x81:
                character.Side = (byte)(value == 0x81 ? 1 : 0);
                character.QuickFight = value != 0;
                break;
            // OVL07.PAS:479-496: a wall set block for slot 1, 2 or 3.
            case 0x322 or 0x324 or 0x326 when value > 0x80:
                wallLoads.Add(new((offset - 0x320) / 2, (byte)(value & 0x7F)));
                break;
        }
    }

    private readonly List<WallSetLoad> wallLoads = [];

    /// <summary>The wall sets the script has asked for by writing their words, or null for none.</summary>
    internal IReadOnlyList<WallSetLoad>? TakeWallLoads()
    {
        if (wallLoads.Count == 0)
        {
            return null;
        }
        WallSetLoad[] loads = [.. wallLoads];
        wallLoads.Clear();
        return loads;
    }

    private bool IsStored(ushort address) =>
        Words(address, out _, out _) || address is >= PoolOfRadianceEcl.CodeBase and < PoolOfRadianceEcl.CodeBase + CodeLength;

    private bool Words(ushort address, out ushort[] block, out int index)
    {
        (block, index) = address switch
        {
            >= GameVariables and < GameVariables + GameLength => (game, address - GameVariables),
            >= SecondVariables and < SecondVariables + SecondLength => (second, address - SecondVariables),
            >= ThirdVariables and < ThirdVariables + ThirdLength => (third, address - ThirdVariables),
            _ => (Array.Empty<ushort>(), -1),
        };
        return index >= 0;
    }
}
