namespace ChampionsOfKrynn.Formats.Scripting;

public static class KrynnZone1Registers
{
    public static readonly ushort EncounterDistance = Address(0x582);
    public static readonly ushort EncounterMorale = Address(0x58C);
    public static readonly ushort CombatResult = Address(0x58E);
    public static readonly ushort MonstersDefeated = Address(0x590);
    public static readonly ushort MoveLocked = Address(0x592);
    public static readonly ushort SearchFlags = Address(0x594);
    public static readonly ushort SurpriseMask = Address(0x596);
    public static readonly ushort PartyMovementModifier = Address(0x6E4);

    private static ushort Address(int byteOffset) =>
        checked((ushort)(
            GbvmMemory.Zone1Base +
            byteOffset / 2));
}
