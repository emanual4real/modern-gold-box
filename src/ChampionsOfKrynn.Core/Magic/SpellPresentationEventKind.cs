namespace ChampionsOfKrynn.Core.Magic;

public enum SpellPresentationEventKind : byte
{
    CastMessage = 0,
    CasterFacesTarget = 1,
    ProjectileAnimation = 2,
    TargetMessage = 3,
    /// <summary>charhlp.pas ScatterCombatIcon (DKK): the burst of an area spell where its bolt landed (decision MG-11).</summary>
    Burst = 4,
}
