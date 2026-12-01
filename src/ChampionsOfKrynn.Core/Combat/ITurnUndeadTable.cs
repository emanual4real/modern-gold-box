namespace ChampionsOfKrynn.Core.Combat;

public interface ITurnUndeadTable
{
    sbyte GetRequirement(int undeadLevel, int turningLevel);
}
