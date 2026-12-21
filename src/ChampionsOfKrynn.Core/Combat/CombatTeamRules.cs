using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatTeamRules
{
    public static CombatSide Enemy(CombatSide side) =>
        side == CombatSide.Player
            ? CombatSide.Enemy
            : CombatSide.Player;

    /// <summary>
    /// The side a character's hostile byte picks (combatst.pas:532-540):
    /// C_Side.PLAYER (0) is the party's; a script turns a member against
    /// the party by writing $81 to its side (eclmenu.pas:SpecialWriteZ1,
    /// line 609).
    /// </summary>
    public static CombatSide SideOf(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Runtime.Hostile == 0
            ? CombatSide.Player
            : CombatSide.Enemy;
    }

    public static CombatTeamCounts Count(
        IEnumerable<CombatantState> combatants)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        var players = 0;
        var enemies = 0;
        foreach (var combatant in combatants)
        {
            if (!combatant.Character.InPlay)
            {
                continue;
            }

            if (combatant.Side == CombatSide.Player)
            {
                players++;
            }
            else
            {
                enemies++;
            }
        }

        return new(players, enemies);
    }
}
