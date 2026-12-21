using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>The game being played: the pictures and the script machine's state.</summary>
public sealed class DkkSession(
    DkkGraphics graphics,
    ScriptMachine machine,
    int disk,
    IReadOnlyList<DeathKnightsCharacter> party,
    ushort vaultFunds)
{
    // gdvars.pas / types.pas:TZone0 addresses.
    private const ushort HourAddress = 0x4BC9;
    private const ushort SkyAAddress = 0x4BFD;
    private const ushort SkyBAddress = 0x4BFE;
    private const ushort MoonPhaseAddress = 0x4CF9;

    public DkkGraphics Graphics { get; } = graphics;

    public IReadOnlyList<DeathKnightsCharacter> Party { get; } = party;

    public ushort VaultFunds { get; } = vaultFunds;

    public int Disk { get; } = disk;

    /// <summary>The game as it stands, for saving.</summary>
    public DkkGameSave ToSave()
    {
        var memory = machine.Memory;
        var (zone0, zone1, zone2) = memory.SaveZones();
        return new(
            Disk,
            machine.ScriptId,
            memory.X,
            memory.Y,
            memory.Facing,
            memory.Event,
            memory.WallAhead,
            Graphics.LoadedWallSets.ToArray(),
            zone0,
            zone1,
            zone2,
            Party,
            VaultFunds);
    }

    public PartyMovement Movement { get; } = new(machine);

    /// <summary>The exploration view of where the party stands, or null when no map is loaded.</summary>
    public DkkViewScene? Scene
    {
        get
        {
            var memory = machine.Memory;
            return machine.Map is { } map
                ? new DkkViewScene(
                    map,
                    memory.X,
                    memory.Y,
                    memory.Facing,
                    memory.Event,
                    memory[SkyAAddress],
                    memory[SkyBAddress],
                    memory[HourAddress],
                    [memory[MoonPhaseAddress], memory[MoonPhaseAddress + 1], memory[MoonPhaseAddress + 2]],
                    machine.ScriptId)
                : null;
        }
    }
}
