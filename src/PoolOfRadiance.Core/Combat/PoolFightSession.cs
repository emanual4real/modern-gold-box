using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What the script's words say about a fight (the second word block, $6B00..$6EFF).</summary>
/// <param name="PartyHitBonus">Added to the party's attack rolls (word 881, low byte, signed).</param>
/// <param name="MonsterHitBonus">Added to the monsters' attack rolls (word 880).</param>
/// <param name="PartyMovementBonus">Added to each party member's movement (word 882).</param>
/// <param name="SurpriseSides">Bit 0 the party, bit 1 the monsters (word 715).</param>
/// <param name="Morale">The monsters' morale (word 710).</param>
/// <param name="Facing">The way the party faces on the map: 0, 2, 4 or 6 for north, east, south, west.</param>
public sealed record PoolFightSettings(
    sbyte PartyHitBonus, sbyte MonsterHitBonus, byte PartyMovementBonus, byte SurpriseSides, byte Morale, int Facing);

/// <summary>
/// A fight being played (OVL08.PAS:RunCombat) on the shared <see cref="CombatLoop{TCreature}"/>, a turn at a step.
/// </summary>
// PORT DEFECT: OVL08.PAS:109-137 settles equal initiatives by a d100 as each turn is picked; the shared CombatOrder
// settles them by coin flips as the round starts.
// Unimplemented: missiles, spells, the
// monsters' special attacks and other effects, spreading clouds, and what follows the fight (experience and treasure).
public sealed class PoolFightSession : IDisposable
{
    private readonly PoolFightServices services;
    private readonly PausableSteps steps;

    public PoolFightSession(
        PoolBattle battle,
        IReadOnlyCollection<ICombatCharacter> party,
        PoolFightSettings settings,
        BaseItemTable items,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(battle);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(random);
        Fight = new PoolFight(battle, party);
        services = new PoolFightServices(Fight, settings, items, random);
        Loop = new CombatLoop<CombatCreature>(Fight.Creatures, Fight, services, random)
        {
            SurpriseMask = settings.SurpriseSides,
        };
        services.Loop = Loop;
        steps = new(Loop.Steps());
    }

    /// <summary>The player's control of the party's turns. Set before the first <see cref="Step"/>.</summary>
    public IPoolManualControl? Manual
    {
        set => services.Manual = value;
    }

    /// <summary>
    /// Makes <see cref="Step"/> also stop at each step and message, as the source draws it and goes on;
    /// <see cref="Showing"/> is true at such a stop. Set before the first <see cref="Step"/>.
    /// </summary>
    public bool ShowAsItHappens
    {
        set => services.Present = value ? steps.Pause : null;
    }

    /// <summary>True when the last <see cref="Step"/> stopped in the middle of a turn to have something shown.</summary>
    public bool Showing => steps.Paused;

    /// <summary>The space bar: the player takes back the members the computer was running.</summary>
    public void Release() => services.ReleaseRequested = true;

    /// <summary>Gives up a fight the screen leaves unfinished.</summary>
    public void Dispose() => steps.Dispose();

    public PoolFight Fight { get; }

    public CombatLoop<CombatCreature> Loop { get; }

    public bool Finished { get; private set; }

    /// <summary>The messages made since the last call, in order.</summary>
    public IReadOnlyList<CombatCue<CombatCreature>> TakeCues()
    {
        CombatCue<CombatCreature>[] taken = [.. services.Cues.Cues];
        services.Cues.Cues.Clear();
        return taken;
    }

    /// <summary>The steps made since the last call, in order.</summary>
    public IReadOnlyList<MoveStep<CombatCreature>> TakeSteps()
    {
        MoveStep<CombatCreature>[] taken = [.. services.Steps];
        services.Steps.Clear();
        return taken;
    }

    /// <summary>
    /// Plays to the next stop: the end of a creature's turn, a wait for the player, or with <see cref="ShowAsItHappens"/>
    /// something to show. False once the fight is over.
    /// </summary>
    public bool Step()
    {
        if (!Finished && !steps.MoveNext())
        {
            Finished = true;
        }

        return !Finished;
    }
}
