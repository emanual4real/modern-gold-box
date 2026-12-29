using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>A fight ready to be played: the arena, everyone on it and the bodies of party members already down.</summary>
public sealed record PoolBattle(
    CombatArenaGrid Arena, IReadOnlyList<CombatCreature> Creatures, IReadOnlyList<PlacedBody> Bodies);

/// <summary>
/// Sets up a fight (OVL10.PAS, PrepareCombatants and PlaceAllCombatants) on the shared placement
/// (<see cref="CombatPlacement"/>), whose tables are this game's too.
/// </summary>
// Unimplemented: the effects that act as a fight starts (hook 8) and the monsters' morale (UpdateMonsterMorale).
public static class PoolBattleSetup
{
    private const int HighestMoraleBase = 100;

    /// <param name="party">The party, companions included, in order.</param>
    /// <param name="monsters">The monsters the script added, in the order it added them.</param>
    /// <param name="distance">How many map cells ahead the monsters start.</param>
    /// <param name="moraleBase">The script's morale for monsters (word $6DC6).</param>
    public static PoolBattle Create(
        IReadOnlyList<PoolCharacter> party,
        IReadOnlyList<PoolCharacter> monsters,
        CombatArenaGrid arena,
        PlacementSettings placement,
        int moraleBase,
        BaseItemTable items)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(arena);

        PoolCharacter[] characters = [.. party, .. monsters];
        var morale = (byte)Math.Min(moraleBase, HighestMoraleBase);
        var creatures = new List<PlacementCreature>(characters.Length);
        for (var index = 0; index < characters.Length; index++)
        {
            var character = characters[index];
            PoolCombatValues.Recalculate(character, items);
            var isPartyMember = index < party.Count;
            var side = (CombatSide)character.Side;
            character.Npc = CombatEntryRules.NpcOnEntry(character.Npc, side, isPartyMember, morale);
            ICombatCharacter fighter = character;
            creatures.Add(new(side, fighter.InPlay, (byte)(character.CombatSize & 0x07), isPartyMember, index));
        }

        var placed = CombatPlacement.PlaceAll(arena, creatures, placement);
        foreach (var body in placed.Bodies)
        {
            arena.SetTerrain(body.X, body.Y, arena.Policy.SpecialTerrains.Corpse);
        }
        return new(arena, [.. placed.Creatures.Select(OnArena)], placed.Bodies);

        CombatCreature OnArena(PlacedCreature spot) => new(characters[spot.Creature.Index])
        {
            Side = spot.Creature.Side,
            X = spot.X,
            Y = spot.Y,
            IconSize = spot.IconSize,
            Facing = spot.Facing,
        };
    }
}
