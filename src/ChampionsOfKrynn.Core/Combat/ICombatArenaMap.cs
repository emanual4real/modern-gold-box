namespace ChampionsOfKrynn.Core.Combat;

public interface ICombatArenaMap
{
    int? GetMovementCost(CombatPosition position);
}
