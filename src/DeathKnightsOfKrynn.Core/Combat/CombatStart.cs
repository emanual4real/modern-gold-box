using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// Begins a fight: combatst.pas:InitCreatureCombatData (lines 481-504) and CombatStart (lines 821-865).
/// </summary>
// Unimplemented: CharHlp.RecalcStats of each creature (combatst.pas:490); the characters are taken as they are.
// Unimplemented: the combat start effects, FxEngine.TriggerEffectsWithCondition(COMBAT_START and 22)
// (combatst.pas:858-859), so no item or spell effect begins with the fight.
// Unimplemented: the screen: the battle-begins text, the tile set, the portrait and the combat interface
// (combatst.pas:823-851); the host owns them. DKK reloads the wilderness tiles every fight (CS-D5), which has no
// effect without graphics.
public static class CombatStart
{
    private const int PlayerSide = 0;
    private const int NonPlayerFlag = 0x80;
    private const int MoraleMask = 0x7F;
    private const int HighestMorale = 102;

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
            var morale = character.Identity.Npc & MoraleMask;
            if (character.Combat.Side == PlayerSide && !isPartyMember && (morale == 0 || morale > HighestMorale))
            {
                character = character with
                {
                    Identity = character.Identity with { Npc = (byte)(moraleBase + NonPlayerFlag) },
                };
            }
            creatures.Add(new PlacementCreature(character, isPartyMember, index));
        }

        var placement = CombatPlacement.PlaceAll(arena, creatures, settings);
        var combatants = placement.Creatures
            .Select(c => new Combatant(c.Creature.Character, c.Creature.IsPartyMember, c.Placed, c.X, c.Y, c.IconSize, c.Facing, c.Creature.Index))
            .ToList();

        // CombatStart: round 0, no cloud, no target, nobody attacked.
        var state = new CombatState(
            arena,
            combatants,
            placement.Bodies,
            placement.Removed.Select(r => r.Character).ToList(),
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
