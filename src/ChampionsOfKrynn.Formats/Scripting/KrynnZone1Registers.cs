using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The GBVM addresses of the named zone-1 words, derived from
/// <see cref="KrynnWorldLayout.Zone1"/>.
/// </summary>
public static class KrynnZone1Registers
{
    public static readonly ushort TrainingMask = Address(KrynnWorldLayout.Zone1.TrainMask);
    /// <summary>zone1^.distReq, the distance ENCOUNTER MENU asks for.</summary>
    public static readonly ushort EncounterDistanceRequest = Address(KrynnWorldLayout.Zone1.EncounterDistanceRequest);
    /// <summary>zone1^.monsterDist, the encounter distance.</summary>
    public static readonly ushort EncounterDistance = Address(KrynnWorldLayout.Zone1.EncounterDistance);
    public static readonly ushort EncounterMorale = Address(KrynnWorldLayout.Zone1.EncounterMorale);
    public static readonly ushort CombatResult = Address(KrynnWorldLayout.Zone1.CombatResult);
    public static readonly ushort MonstersDefeated = Address(KrynnWorldLayout.Zone1.MonstersDefeated);
    public static readonly ushort MoveLocked = Address(KrynnWorldLayout.Zone1.MoveLocked);
    public static readonly ushort SearchFlags = Address(KrynnWorldLayout.Zone1.SearchFlags);
    public static readonly ushort SurpriseMask = Address(KrynnWorldLayout.Zone1.SurpriseMask);
    /// <summary>zone1^.leaveMap (types.pas, line 539), set by explore.pas:MoveForward.</summary>
    public static readonly ushort LeaveMap = Address(KrynnWorldLayout.Zone1.LeaveMap);
    /// <summary>
    /// zone1^.picLoading (GBVM $7EE1, eclmenu.pas:GBVM_PIC_LOADING): 255
    /// shows a PIC picture, else the portrait head drawn with it.
    /// </summary>
    public static readonly ushort PictureLoading = Address(KrynnWorldLayout.Zone1.PictureLoading);
    public static readonly ushort EnterTemple = Address(KrynnWorldLayout.Zone1.EnterTemple);
    public static readonly ushort NoCombatItems = Address(KrynnWorldLayout.Zone1.NoCombatItems);
    public static readonly ushort ReviveFlag = Address(KrynnWorldLayout.Zone1.ReviveFlag);
    public static readonly ushort AttackedAlly = Address(KrynnWorldLayout.Zone1.AttackedAlly);
    public static readonly ushort PartySize = Address(KrynnWorldLayout.Zone1.PartySize);
    public static readonly ushort DivisionRemainder = Address(KrynnWorldLayout.Zone1.DivisionRemainder);
    public static readonly ushort EnterShop = Address(KrynnWorldLayout.Zone1.EnterShop);
    public static readonly ushort PriceLevel = Address(KrynnWorldLayout.Zone1.PriceLevel);
    public static readonly ushort MonsterThac0Modifier = Address(KrynnWorldLayout.Zone1.MonsterThac0Modifier);
    public static readonly ushort PartyThac0Modifier = Address(KrynnWorldLayout.Zone1.PartyThac0Modifier);
    public static readonly ushort PartyMovementModifier = Address(KrynnWorldLayout.Zone1.PartyMovementModifier);

    private static ushort Address(int byteOffset) =>
        KrynnWorldLayout.Zone1Address(byteOffset);
}
