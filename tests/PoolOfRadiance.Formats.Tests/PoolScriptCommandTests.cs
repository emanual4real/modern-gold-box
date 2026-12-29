using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolScriptCommandTests
{
    private static PoolScriptMachine Machine(params byte[] code)
    {
        var start = 0x9914;
        byte[] entry = [0, 2, (byte)start, (byte)(start >> 8)];
        var machine = new PoolScriptMachine(new SystemRandom());
        machine.Load([0, 0, .. entry, .. entry, .. entry, .. entry, .. entry, .. code]);
        return machine;
    }

    private static List<ScriptEvent> Run(PoolScriptMachine machine) => machine.Run(PoolScriptEntry.Step).ToList();

    // OVL03.PAS:1917-1928 and 2140-2160: command 61 clears the picture window; command 60 then draws the run of words at
    // its address, each low byte plus one, up to a 0.
    [Fact]
    public void GlyphsAreDrawnAfterThePictureWindowIsCleared()
    {
        // Command 61, command 60 at $4C00, end.
        var machine = Machine(61, 60, 1, 0x00, 0x4C, 0x00);
        machine.Memory[0x4C00] = 0x40;
        machine.Memory[0x4C01] = 0x41;
        machine.Memory[0x4C02] = 0;

        var events = Run(machine);

        Assert.IsType<ClearPictureEvent>(events[0]);
        var run = Assert.IsType<GlyphRunEvent>(events[1]);
        Assert.Equal([0x41, 0x42], run.Glyphs);
        Assert.True(run.InPictureWindow);
    }

    // OVL03.PAS:2109-2110: command 56 with 8 is the ending, in the area's tile set.
    [Fact]
    public void SpecialScreenEightShowsTheEnding()
    {
        var machine = Machine(56, 0, 8, 0x00);
        machine.Memory.TileSet = 5;

        var ending = Assert.IsType<EndingEvent>(Run(machine)[0]);

        Assert.Equal(5, ending.TileSet);
    }

    // OVL17.PAS:729-737, SaveGame: the tile set goes to word $312 of the second block and comes back from there.
    [Fact]
    public void TheTileSetAndWallSetsComeBackWithASavedGame()
    {
        var saved = Machine(0x00);
        saved.Memory.TileSet = 5;
        saved.Memory[0x4AFA] = 7;
        var loaded = Machine(0x00);

        loaded.Memory.Restore(saved.Memory.Snapshot());

        Assert.Equal((5, 7), (loaded.Memory.TileSet, loaded.Memory[0x4AFA]));
    }

    // OVL07.PAS:895-920, StepPartyForward: off one edge and in at the other.
    [Fact]
    public void TheStepActionMovesThePartyRoundTheMap()
    {
        var machine = Machine(45, 1, 0x1E, 0xC0, 0x00);
        machine.Memory.Column = 0;
        machine.Memory.Row = 4;
        machine.Memory.Facing = MapFacing.West;
        machine.EventAt = (column, row) => (byte)(column + row);

        Run(machine);

        Assert.Equal((15, 4, true), (machine.Memory.Column, machine.Memory.Row, machine.Memory.PartyMoved));
        Assert.Equal(19, machine.Memory.Event);
    }

    // OVL07.PAS:465-476, SetCharacterVar: $87 in $6C00 turns the selected member to stone, and $81 in $6C0C sends it to
    // the other side.
    [Fact]
    public void AScriptSetsTheSelectedMembersStateAndSide()
    {
        var member = new PoolCharacter { Name = "ONE" };
        var machine = Machine(0x00);
        machine.Memory.Party = new OneMember(member);

        machine.Memory[0x6C00] = 0x87;
        machine.Memory[0x6C0C] = 0x81;
        machine.Memory[0x6B21] = 0x83;

        Assert.Equal((CreatureStatus.Stoned, (byte)1), (member.Status, member.Side));
        Assert.Equal((0x80, 0x81), (machine.Memory[0x6C00], machine.Memory[0x6C0C]));
        Assert.Equal(new ModernGoldBox.Core.Magic.StoredSpell(3, true), member.MemorizedSpells[2]);
    }

    private sealed class OneMember(PoolCharacter member) : IPoolScriptParty
    {
        public IReadOnlyList<PoolCharacter> Members { get; } = [member];

        public int Selected { get; set; }

        public void RemoveSelected()
        {
        }

        public IReadOnlyList<long> PassMinutes(int minutes) => [0, 0, 0, 0, 0, 0, 0];

        public void ItemsChanged(PoolCharacter changed)
        {
        }

        public void Join(PoolCharacter joined)
        {
        }
    }
}
