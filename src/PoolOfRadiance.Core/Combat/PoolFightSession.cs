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
/// <param name="NoCasting">No magic works here (word 229): the player is offered no Cast.</param>
public sealed record PoolFightSettings(
    sbyte PartyHitBonus, sbyte MonsterHitBonus, byte PartyMovementBonus, byte SurpriseSides, byte Morale, int Facing,
    bool InDungeon = true, bool NoCasting = false);

/// <summary>
/// A fight being played (OVL08.PAS:RunCombat) on the shared <see cref="CombatLoop{TCreature}"/>, a turn at a step.
/// </summary>
// DECIDED (user, 2026-12-29): OVL08.PAS:109-137 settles equal initiatives by a d100 as each turn is picked; the shared CombatOrder
// settles them by coin flips as the round starts.
public sealed class PoolFightSession : SteppedFight
{
    private readonly PoolFightServices services;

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
        Loop = new CombatLoop<PoolCreature>(Fight.Creatures, Fight, services, random)
        {
            SurpriseMask = settings.SurpriseSides,
        };
        services.Loop = Loop;
        Play(Loop.Steps());
    }

    /// <summary>The player's control of the party's turns. Set before the first <see cref="Step"/>.</summary>
    public IPoolManualControl? Manual
    {
        set => services.Manual = value;
    }

    protected override void SetPresenter(Action? present) => services.Present = present;

    /// <summary>The space bar: the player takes back the members the computer was running.</summary>
    public void Release() => services.ReleaseRequested = true;

    public PoolFight Fight { get; }

    /// <summary>Alt-M's setting for this fight; the player's control turns it over.</summary>
    public QuickFightMagic Magic => services.Magic;

    /// <summary>The readied weapon's name, for the panel.</summary>
    public string? WeaponName(PoolCreature creature) => services.WeaponName(creature);

    /// <summary>The creature whose turn began since this was last called, or null.</summary>
    public PoolCreature? TakeTurnCursor()
    {
        var creature = services.TurnBegun;
        services.TurnBegun = null;
        return creature;
    }

    public CombatLoop<PoolCreature> Loop { get; }

    /// <summary>The messages made since the last call, in order.</summary>
    public IReadOnlyList<CombatCue<PoolCreature>> TakeCues()
    {
        CombatCue<PoolCreature>[] taken = [.. services.Cues.Cues];
        services.Cues.Cues.Clear();
        return taken;
    }

    /// <summary>The missiles that flew since the last call, in order.</summary>
    public IReadOnlyList<FlightPath> TakeFlights()
    {
        FlightPath[] taken = [.. services.Flights];
        services.Flights.Clear();
        return taken;
    }

    /// <summary>The steps made since the last call, in order.</summary>
    public IReadOnlyList<MoveStep<PoolCreature>> TakeSteps()
    {
        MoveStep<PoolCreature>[] taken = [.. services.Steps];
        services.Steps.Clear();
        return taken;
    }
}
