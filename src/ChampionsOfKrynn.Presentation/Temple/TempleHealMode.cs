namespace ChampionsOfKrynn.Presentation.Temple;

public enum TempleHealMode
{
    /// <summary>The ten services with the Heal/Exit command row.</summary>
    List,

    /// <summary>"cast cure anyway: " Yes/No (temple.pas:ConfirmCureAnyway).</summary>
    ConfirmAnyway,

    /// <summary>"pay for cure " Yes/No (temple.pas:ConfirmCureCost).</summary>
    ConfirmCost,

    /// <summary>"is cured." shown for the game-speed pause.</summary>
    Cured,
}
