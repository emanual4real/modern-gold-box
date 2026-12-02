namespace ChampionsOfKrynn.Core.Combat;

public static class CombatTeamRules
{
    public static CombatSide Enemy(CombatSide side) =>
        side == CombatSide.Player
            ? CombatSide.Enemy
            : CombatSide.Player;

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
