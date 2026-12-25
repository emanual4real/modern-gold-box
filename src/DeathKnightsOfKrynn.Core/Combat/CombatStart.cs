using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// Begins a fight: combatst.pas:InitCreatureCombatData (lines 481-504) and CombatStart (lines 821-865).
/// </summary>
// Unimplemented: CharHlp.RecalcStats of each creature (combatst.pas:490); the characters are taken as they are.
// Unimplemented: the combat start effects, FxEngine.TriggerEffectsWithCondition(COMBAT_START and 22)
// (combatst.pas:858-859), so no item or spell effect begins with the fight.
// Unimplemented: the screen: the battle-begins text, the tile set, the portrait and the combat interface
// (combatst.pas:823-851); the host owns them. The source reloads the wilderness tiles every fight (CS-D5, combatst.pas:465);
// DECIDED (user, 2026-12-23, Fix): the port loads them when needed, which is a host matter.
public static class CombatStart
{
    /// <param name="arena">The arena, built by <see cref="CombatArena"/>. Bodies are laid on it.</param>
    /// <param name="characters">Every creature of the fight in list order: the party first, then monsters and allies.</param>
    /// <param name="partySize">zone1^.partySize: creatures after this many are not party members.</param>
    /// <param name="settings">What placement is made from.</param>
    /// <param name="moraleBase">zone1^.moraleBase, the morale a friendly non-party creature without morale gets.</param>
    public static CombatState Begin(
        CombatArena arena,
        IReadOnlyList<DeathKnightsCharacter> characters,
        int partySize,
        PlacementSettings settings,
        byte moraleBase)
    {
        ArgumentNullException.ThrowIfNull(arena);
        ArgumentNullException.ThrowIfNull(characters);

        // InitCreatureCombatData: the facing it also sets is set again by PlaceAllCreatures.
        var creatures = new List<PlacementCreature>();
        for (var index = 0; index < characters.Count; index++)
        {
            var character = characters[index];
            var isPartyMember = index + 1 <= partySize;
            var side = (CombatSide)character.Combat.Side;
            character.Identity.Npc = CombatEntryRules.NpcOnEntry(character.Identity.Npc, side, isPartyMember, moraleBase);
            creatures.Add(new PlacementCreature(
                side,
                character.Enabled,
                (byte)(character.Appearance.IconDimensions & 0x07),
                isPartyMember,
                index));
        }

        var placement = CombatPlacement.PlaceAll(arena, creatures, settings);
        foreach (var body in placement.Bodies)
        {
            arena.SetTerrain(body.X, body.Y, arena.Policy.SpecialTerrains.Corpse);
        }
        var combatants = placement.Creatures
            .Select(c => new Combatant(characters[c.Creature.Index], c.Creature.IsPartyMember, c.Placed, c.X, c.Y, c.IconSize, c.Facing, c.Creature.Index))
            .ToList();

        // CombatStart: round 0, no cloud, no target, nobody attacked.
        var state = new CombatState(
            arena,
            combatants,
            placement.Bodies,
            placement.Removed.Select(r => characters[r.Index]).ToList(),
            placement.Removed.Select(r => r.Index).ToList())
        {
            RoundNumber = 0,
            RoundLimit = CombatState.DefaultRoundLimit,
            CurrentAttackRoll = 0,
            AttackedAllies = 0,
            InCombat = true,
        };
        state.HostileHpPercent = HostileHpPercent(combatants, state.HostileHpPercent);
        return state;
    }

    /// <summary>cbtacts.pas:UpdateHostileHpPercent, lines 1342-1361; it keeps <paramref name="previous"/> when the hostiles have no hit points at all.</summary>
    public static int HostileHpPercent(IEnumerable<Combatant> combatants, int previous)
    {
        var maximum = 0;
        var current = 0;
        foreach (var combatant in combatants)
        {
            if (combatant.Side != 1)
            {
                continue;
            }
            if (combatant.Character.Enabled)
            {
                current += combatant.Character.HitPoints.Current;
            }
            maximum += combatant.Character.HitPoints.Maximum;
        }
        return maximum > 0 ? 20 * current / maximum * 5 : previous;
    }
}
