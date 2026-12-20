using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.World;

/// <summary>
/// The byte offsets of the named words of the world zones, each stated once.
/// Zone 0 and zone 1 are word banks scripts address by GBVM address
/// (c_gbvm.pas:6-17); the engine reads the same storage by the names of
/// TZone0 and TZone1 (types.pas:441-512). Every word is two bytes,
/// little-endian. A GBVM address is <c>base + offset / 2</c>.
/// </summary>
/// <remarks>
/// A name is the Pascal field name where types.pas declares one. A word the
/// port uses that types.pas leaves inside an unnamed lead array is named
/// from the routine that uses it, and says so.
/// </remarks>
public static class KrynnWorldLayout
{
    public const int Zone0Length = 2_048;
    public const int Zone1Length = 2_048;
    public const int Zone2Length = 1_024;
    public const int WordSize = sizeof(ushort);

    /// <summary>The GBVM address of a zone 0 byte offset.</summary>
    public static ushort Zone0Address(int byteOffset) =>
        checked((ushort)(GbvmMemory.Zone0Base + byteOffset / WordSize));

    /// <summary>The GBVM address of a zone 1 byte offset.</summary>
    public static ushort Zone1Address(int byteOffset) =>
        checked((ushort)(GbvmMemory.Zone1Base + byteOffset / WordSize));

    /// <summary>GBVM bank 0, TZone0 (types.pas:454-486).</summary>
    public static class Zone0
    {
        /// <summary>partyX, the party's overland position.</summary>
        public const int PartyX = 0x186;
        public const int PartyY = 0x188;
        /// <summary>mapId, the id of the loaded 3D map (c_gbvm.pas GEO_MAP_ID).</summary>
        public const int MapId = 0x18A;
        /// <summary>
        /// The seven clock words, tick to year (vars[$4BC6..$4BCC],
        /// gametime.pas:201-208; types.pas:473-478).
        /// </summary>
        public const int Clock = 0x18C;
        public const int ClockWordCount = 7;
        /// <summary>castLock (c_gbvm.pas ANTI_MAGIC): nonzero where magic is forbidden.</summary>
        public const int AntiMagic = 0x1CA;
        /// <summary>view3dFlag (c_gbvm.pas VIEW_3D).</summary>
        public const int View3D = 0x1CC;
        public const int Gfx1 = 0x1CE;
        public const int Gfx2 = 0x1D0;
        /// <summary>prevX, the party's position before its last overland step.</summary>
        public const int PreviousX = 0x1E0;
        public const int PreviousY = 0x1E2;
        /// <summary>prevEcl, the script to return to.</summary>
        public const int PreviousEcl = 0x1E4;
        /// <summary>areaLock: nonzero, no automap and no coordinates.</summary>
        public const int AreaLock = 0x1F6;
        /// <summary>
        /// The game speed word. types.pas leaves $1F8 inside
        /// skyIndexNormalLead; the port keeps GDVars.gameDelay here
        /// (camp.pas:892-908 uses 0..9).
        /// </summary>
        public const int GameDelay = 0x1F8;
        public const int SkyIndexNormal = 0x1FA;
        public const int SkyIndexHighEvent = 0x1FC;
        /// <summary>
        /// Display option bits: 2 pictures, 1 animations. types.pas leaves
        /// $1FE inside areaViewLead; the port uses it for the options menu.
        /// </summary>
        public const int DisplayOptions = 0x1FE;
        public const int PicturesBit = 2;
        public const int AnimationsBit = 1;
        public const int AreaView = 0x270;
        /// <summary>
        /// dungeonLevel, which camp.pas:864-879 reads and writes as the
        /// difficulty (vars[$4CF4]).
        /// </summary>
        public const int Difficulty = 0x3E8;
        public const int MirrorDuel = 0x3EA;
        public const int WildOn = 0x3EE;
        /// <summary>bankFlag; vars[$4CF8] is its address (camp.pas:360-365).</summary>
        public const int BankFlag = 0x3F0;
        /// <summary>topJunction0..2, the top-border phases (gametime.pas:55-68).</summary>
        public const int TopJunction = 0x3F2;
        public const int TopJunctionCount = 3;
        /// <summary>
        /// The step counters of the top-border phases. types.pas leaves
        /// $3F8..$3FD inside facingOffsetLead; gametime.pas:46-75 uses them.
        /// </summary>
        public const int TopJunctionCounter = 0x3F8;
        public const int FacingOffset = 0x3FE;
    }

    /// <summary>GBVM bank 1, TZone1 (types.pas:489-531).</summary>
    public static class Zone1
    {
        public const int TrainMask = 0x550;
        /// <summary>distReq, the distance ENCOUNTER MENU asks for.</summary>
        public const int EncounterDistanceRequest = 0x580;
        /// <summary>monsterDist, the encounter distance.</summary>
        public const int EncounterDistance = 0x582;
        /// <summary>moraleBase.</summary>
        public const int EncounterMorale = 0x58C;
        public const int CombatResult = 0x58E;
        /// <summary>monstersDef.</summary>
        public const int MonstersDefeated = 0x590;
        public const int MoveLocked = 0x592;
        public const int SearchFlags = 0x594;
        public const int SurpriseMask = 0x596;
        public const int RestPeriod = 0x5A4;
        /// <summary>interruptPct.</summary>
        public const int RestInterruptChance = 0x5A6;
        public const int LeaveMap = 0x5AA;
        public const int PictureLoading = 0x5C2;
        public const int EnterTemple = 0x5C4;
        public const int NoCombatItems = 0x5C6;
        public const int ReviveFlag = 0x5CC;
        public const int AttackedAlly = 0x666;
        public const int PartySize = 0x67C;
        /// <summary>divRem.</summary>
        public const int DivisionRemainder = 0x67E;
        public const int EnterShop = 0x6D8;
        public const int PriceLevel = 0x6DA;
        /// <summary>modMonThac0.</summary>
        public const int MonsterThac0Modifier = 0x6E0;
        /// <summary>modPartyThac0.</summary>
        public const int PartyThac0Modifier = 0x6E2;
        /// <summary>modPartyMove.</summary>
        public const int PartyMovementModifier = 0x6E4;
        /// <summary>
        /// The disk number the original-layout save writer stores in zone 1.
        /// types.pas names no field here; the word is removed with the
        /// original save layout.
        /// </summary>
        public const int SavedDisk = 0x624;
    }
}
