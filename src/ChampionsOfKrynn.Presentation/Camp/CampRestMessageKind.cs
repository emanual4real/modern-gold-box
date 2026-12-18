namespace ChampionsOfKrynn.Presentation.Camp;

public enum CampRestMessageKind
{
    SpellCompleted,
    PartyHealed,
    Interrupted,
    CreatureMessage,
    /// <summary>charhlp.pas:965-971 PrintBottomLine: row 24.</summary>
    BottomLine,
    /// <summary>
    /// A sound command with the previous creature message still shown
    /// (CbtMap.CreatureDowned outside combat, cbtmap.pas:529-531).
    /// </summary>
    Sound,
}
