using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// The state of a CoK fight on the shared combat loop: the source's globals the shared routines keep outside the creatures. This and
/// the types beside it replace <see cref="CombatSession"/> once the fight runs on them; until then nothing in the game uses them.
/// </summary>
public sealed class ChampionsFightState(CombatArenaGrid arena) : ICombatField<CombatantState>
{
    public CombatArenaGrid Arena => arena;

    /// <summary>The bodies placed as the fight began.</summary>
    public IReadOnlyList<PlacedBody> Bodies { get; init; } = [];

    public List<SpellCloud<CombatantState>> Clouds { get; } = [];

    public List<DownedBody<CombatantState>> Downed { get; } = [];

    public bool InCombat { get; set; } = true;

    /// <summary>The party has attacked one of its own.</summary>
    public bool AttackedAlly { get; set; }

    public int RoundNumber { get; set; }

    public int RoundLimit { get; set; }

    /// <summary>GDVars.gAttackRoll.</summary>
    public int CurrentAttackRoll { get; set; }

    /// <summary>GDVars.hostileHpPercent: what the monsters have left, in steps of 5.</summary>
    public byte HostileHpPercent { get; set; }

    /// <summary>The space bar was pressed while the computer played; the next check takes it.</summary>
    public bool ReleaseRequested { get; set; }

    /// <summary>The used-up thrown weapons, which join the treasure (GDVars.treasureItems, cbtacts.pas:930-946).</summary>
    public List<Item> ThrownTreasure { get; } = [];
}
