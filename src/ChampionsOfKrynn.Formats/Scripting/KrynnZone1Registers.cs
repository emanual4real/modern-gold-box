namespace ChampionsOfKrynn.Formats.Scripting;

public static class KrynnZone1Registers
{
    public static readonly ushort TrainingMask = Address(0x550);
    /// <summary>zone1^.distReq, the distance ENCOUNTER MENU asks for.</summary>
    public static readonly ushort EncounterDistanceRequest = Address(0x580);
    /// <summary>zone1^.monsterDist, the encounter distance.</summary>
    public static readonly ushort EncounterDistance = Address(0x582);
    public static readonly ushort EncounterMorale = Address(0x58C);
    public static readonly ushort CombatResult = Address(0x58E);
    public static readonly ushort MonstersDefeated = Address(0x590);
    public static readonly ushort MoveLocked = Address(0x592);
    public static readonly ushort SearchFlags = Address(0x594);
    public static readonly ushort SurpriseMask = Address(0x596);
    /// <summary>zone1^.leaveMap (types.pas, line 539), set by explore.pas:MoveForward.</summary>
    public static readonly ushort LeaveMap = Address(0x5AA);
    /// <summary>
    /// zone1^.picLoading (GBVM $7EE1, eclmenu.pas:GBVM_PIC_LOADING): 255
    /// shows a PIC picture, else the portrait head drawn with it.
    /// </summary>
    public static readonly ushort PictureLoading = Address(0x5C2);
    public static readonly ushort EnterTemple = Address(0x5C4);
    public static readonly ushort NoCombatItems = Address(0x5C6);
    public static readonly ushort ReviveFlag = Address(0x5CC);
    public static readonly ushort PartySize = Address(0x67C);
    public static readonly ushort DivisionRemainder = Address(0x67E);
    public static readonly ushort EnterShop = Address(0x6D8);
    public static readonly ushort PriceLevel = Address(0x6DA);
    public static readonly ushort MonsterThac0Modifier = Address(0x6E0);
    public static readonly ushort PartyThac0Modifier = Address(0x6E2);
    public static readonly ushort PartyMovementModifier = Address(0x6E4);

    private static ushort Address(int byteOffset) =>
        checked((ushort)(
            GbvmMemory.Zone1Base +
            byteOffset / 2));
}
