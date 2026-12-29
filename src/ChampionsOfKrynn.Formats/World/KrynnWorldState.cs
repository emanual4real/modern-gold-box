using ChampionsOfKrynn.Core.Combat;
using Krynn.Core.Moons;
namespace ChampionsOfKrynn.Formats.World;

using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Game;

/// <summary>
/// The world zones of Champions of Krynn, with the engine's named view of
/// them (types.pas:441-512). Offsets are named once, in
/// <see cref="KrynnWorldLayout"/>.
/// </summary>
public sealed class KrynnWorldState : IKrynnWorld
{
    public const int Zone0Length = KrynnWorldLayout.Zone0Length;
    public const int Zone1Length = KrynnWorldLayout.Zone1Length;
    public const int Zone2Length = KrynnWorldLayout.Zone2Length;
    public const int WallSlotCount = 3;

    private readonly byte[] zone0 =
        new byte[Zone0Length];
    private readonly byte[] zone1 =
        new byte[Zone1Length];
    private readonly byte[] zone2 =
        new byte[Zone2Length];
    private short[] wallIds =
        new short[WallSlotCount];
    private short[] wallSlots =
        new short[WallSlotCount];

    public KrynnWorldState()
    {
        IsRestored = false;
    }

    public static KrynnWorldState CreateNewGame()
    {
        var state = new KrynnWorldState();
        // gameinit.pas:158 and 269: a new game starts at game speed 4.
        state.SetGameDelay(4);
        // gameinit.pas:121-126: zone 0 is cleared, then VIEW_3D is set to 1,
        // so the party starts in a 3D area unless a script says otherwise.
        // The demo's script (ECL2 #57) relies on it: it loads a 3D map and
        // draws the approaching monster's sprite only in a 3D area
        // (eclvm.pas:506, eclmenu.pas:395).
        // Unimplemented: the other gameinit.pas:121-126 values, difficulty
        // vars[$4CF4] = 3 and the robe order bytes $4CF9..$4CFB = 2: the
        // camp options hold the difficulty, and the robe bytes are not
        // written until a robe is first worn.
        WriteWord(
            state.zone0,
            KrynnWorldLayout.Zone0.View3D,
            1);
        state.WriteTopJunction(0, 2);
        state.WriteTopJunction(1, 2);
        state.WriteTopJunction(2, 2);
        return state;
    }

    public KrynnWorldState(
        ReadOnlySpan<byte> zone0,
        ReadOnlySpan<byte> zone1,
        ReadOnlySpan<byte> zone2,
        byte currentDisk,
        sbyte mapX,
        sbyte mapY,
        byte facing,
        byte wallAhead,
        byte mapEvent,
        byte previousLocationType,
        byte interfaceState,
        ReadOnlySpan<short> wallIds,
        ReadOnlySpan<short> wallSlots)
    {
        ReplaceZones(zone0, zone1, zone2);
        CurrentDisk = currentDisk;
        MapX = mapX;
        MapY = mapY;
        Facing = facing;
        WallAhead = wallAhead;
        MapEvent = mapEvent;
        PreviousLocationType =
            previousLocationType;
        InterfaceState = interfaceState;
        ReplaceWallSlots(
            wallIds,
            wallSlots);
        IsRestored = true;
    }

    public byte CurrentDisk { get; set; }

    /// <summary>
    /// The 3D map cells the party has stood in. The source keeps none.
    /// </summary>
    public ModernGoldBox.Formats.ExploredCells ExploredCells { get; } = new();

    public bool IsRestored { get; private set; }

    public byte GeoMapId =>
        (byte)ReadWord(zone0, KrynnWorldLayout.Zone0.MapId);
    public int OverlandX =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.PartyX);
    public int OverlandY =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.PartyY);

    public bool View3D =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.View3D) != 0;

    /// <summary>
    /// c_gbvm.pas:ANTI_MAGIC ($4BE5): nonzero where magic is forbidden;
    /// eclmenu.pas:286 clears it when the area changes.
    /// </summary>
    public bool AntiMagic =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.AntiMagic) != 0;

    public bool AreaLocked =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.AreaLock) != 0;

    /// <summary>
    /// zone0^.wildOn ($3EE, types.pas:503-504; GBVM word $4CF7): nonzero
    /// while the overland map menu may be shown (explore.pas:420). The
    /// overland script (ECL1 #16) sets it at its initial entry and clears
    /// it before each NEWECL into a town or dungeon.
    /// </summary>
    public bool WildernessOn =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.WildOn) != 0;

    public byte FacingOffset =>
        unchecked((byte)ReadWord(zone0, KrynnWorldLayout.Zone0.FacingOffset));

    public byte PreviousEclId =>
        (byte)ReadWord(zone0, KrynnWorldLayout.Zone0.PreviousEcl);

    public ushort BankFlag =>
        ReadWord(zone0, KrynnWorldLayout.Zone0.BankFlag);

    public byte Difficulty =>
        unchecked((byte)ReadWord(zone0, KrynnWorldLayout.Zone0.Difficulty));

    /// <summary>
    /// camp.pas:DisplaySpellSlots, lines 360-365: the bonus spells of a
    /// robe order are zone0^.vars[robeOrder + $4CF8], 1 or 2, and none for
    /// any other value. The words are the top-border phases gametime.pas
    /// steps (lines 55-68; $4CF9 for robe 1, $4CFA for robe 2, $4CFB for
    /// 3), which a new game starts at 2 (gameinit.pas:122-124, 259-261).
    /// Every robe order byte indexes zone 0 ($4CF9..$4DF7, inside
    /// $4B00..$4EFF, c_gbvm.pas:8-9), so none is refused. Order 0 has no
    /// bonus: line 359 tests robeOrder > 0 before reading.
    /// </summary>
    public byte MageRobeBonusSpells(byte robeOrder)
        => MoonCalendar.BonusSpells(RobeMoonPhase(robeOrder));

    public byte RobeMoonPhase(byte robeOrder)
    {
        if (robeOrder == 0)
        {
            return 0;
        }

        var phase = ReadWord(
            zone0,
            KrynnWorldLayout.Zone0.BankFlag + robeOrder * sizeof(ushort));
        return phase <= byte.MaxValue ? (byte)phase : (byte)0;
    }

    public void SetDifficulty(byte value)
    {
        if (value is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Difficulty must be between 1 and 5.");
        }
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(KrynnWorldLayout.Zone0.Difficulty, sizeof(ushort)),
            value);
    }

    public byte GameDelay =>
        (byte)ReadWord(zone0, KrynnWorldLayout.Zone0.GameDelay);

    public void SetGameDelay(byte value)
    {
        if (value > 9)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Game delay must be between 0 and 9.");
        }
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(KrynnWorldLayout.Zone0.GameDelay, sizeof(ushort)),
            value);
    }

    public void SetPreviousEclId(byte value) =>
        WriteWord(zone0, KrynnWorldLayout.Zone0.PreviousEcl, value);

    public bool AttackedAlly =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.AttackedAlly) != 0;

    public void SetAttackedAlly(bool value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone1.AsSpan(KrynnWorldLayout.Zone1.AttackedAlly, sizeof(ushort)),
            value ? (ushort)1 : (ushort)0);

    public ushort EncounterDistance =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.EncounterDistance);

    public ushort EncounterMorale =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.EncounterMorale);

    public ushort CombatResult =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.CombatResult);

    public ushort MonstersDefeated =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.MonstersDefeated);

    public byte MoveLocked =>
        (byte)ReadWord(zone1, KrynnWorldLayout.Zone1.MoveLocked);

    public ushort SearchFlags =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.SearchFlags);

    public byte SurpriseMask =>
        (byte)ReadWord(zone1, KrynnWorldLayout.Zone1.SurpriseMask);

    public byte PartyMovementModifier =>
        unchecked((byte)ReadWord(zone1, KrynnWorldLayout.Zone1.PartyMovementModifier));

    /// <summary>zone1^.modPartyThac0 and modMonThac0.</summary>
    public ZoneThac0Modifiers ZoneThac0 => ZoneThac0Modifiers.FromWords(
        ReadWord(zone1, KrynnWorldLayout.Zone1.PartyThac0Modifier),
        ReadWord(zone1, KrynnWorldLayout.Zone1.MonsterThac0Modifier));

    public void SetEncounterDistance(ushort value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.EncounterDistance, value);

    public void SetEncounterMorale(ushort value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.EncounterMorale, value);

    public void SetCombatResult(ushort value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.CombatResult, value);

    public void SetMonstersDefeated(ushort value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.MonstersDefeated, value);

    public void SetMoveLocked(byte value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.MoveLocked, value);

    public void SetSearchFlags(ushort value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.SearchFlags, value);

    public void SetSurpriseMask(byte value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.SurpriseMask, value);

    public void SetPartyMovementModifier(byte value) =>
        WriteWord(zone1, KrynnWorldLayout.Zone1.PartyMovementModifier, value);

    public ushort RestPeriod =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.RestPeriod);

    public ushort RestInterruptChance =>
        ReadWord(zone1, KrynnWorldLayout.Zone1.RestInterruptChance);

    public void SetRestInterruption(
        ushort period,
        ushort chance)
    {
        WriteWord(zone1, KrynnWorldLayout.Zone1.RestPeriod, period);
        WriteWord(zone1, KrynnWorldLayout.Zone1.RestInterruptChance, chance);
    }

    public ushort TopJunction(int index)
    {
        if (index is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return ReadWord(zone0, KrynnWorldLayout.Zone0.TopJunction + index * sizeof(ushort));
    }

    public (int First, int Second, int Third) TopJunctions =>
        (
            TopJunction(0),
            TopJunction(1),
            TopJunction(2));

    public ushort TopJunctionCounter(int index)
    {
        if (index is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return ReadWord(zone0, KrynnWorldLayout.Zone0.TopJunctionCounter + index * sizeof(ushort));
    }

    public void SetTopJunctionCounter(int index, ushort value)
    {
        if (index is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        WriteWord(
            zone0,
            KrynnWorldLayout.Zone0.TopJunctionCounter + index * sizeof(ushort),
            value);
    }

    // CoK keeps each moon's counter and phase as words in zone 0; the shared calendar
    // holds bytes. The counters never pass 8 and the phases 3 in a valid world.
    // CoK's border symbols (phase + 286, 282, 290) are drawn from TopJunctions.
    public void AdvanceTopJunctions()
    {
        var moons = new MoonCalendar([286, 282, 290]);
        for (var i = 0; i < 3; i++)
        {
            moons.Counter[i] = (byte)ReadWord(zone0, KrynnWorldLayout.Zone0.TopJunctionCounter + i * sizeof(ushort));
            moons.Phase[i] = (byte)ReadWord(zone0, KrynnWorldLayout.Zone0.TopJunction + i * sizeof(ushort));
        }

        moons.Step();
        for (var i = 0; i < 3; i++)
        {
            WriteWord(zone0, KrynnWorldLayout.Zone0.TopJunctionCounter + i * sizeof(ushort), moons.Counter[i]);
            WriteWord(zone0, KrynnWorldLayout.Zone0.TopJunction + i * sizeof(ushort), moons.Phase[i]);
        }
    }

    private void WriteTopJunction(
        int index,
        ushort phase)
    {
        WriteWord(
            zone0,
            KrynnWorldLayout.Zone0.TopJunction + index * sizeof(ushort),
            phase);
    }

    public bool PicturesEnabled =>
        (ReadWord(zone0, KrynnWorldLayout.Zone0.DisplayOptions) &
         KrynnWorldLayout.Zone0.PicturesBit) != 0;

    public bool AnimationsEnabled =>
        (ReadWord(zone0, KrynnWorldLayout.Zone0.DisplayOptions) &
         KrynnWorldLayout.Zone0.AnimationsBit) != 0;

    // The other bits of the display option word are left as they are.
    public void SetPicturesEnabled(bool value) =>
        SetDisplayOption(KrynnWorldLayout.Zone0.PicturesBit, value);

    public void SetAnimationsEnabled(bool value) =>
        SetDisplayOption(KrynnWorldLayout.Zone0.AnimationsBit, value);

    private void SetDisplayOption(int bit, bool value)
    {
        var word = ReadWord(zone0, KrynnWorldLayout.Zone0.DisplayOptions);
        WriteWord(
            zone0,
            KrynnWorldLayout.Zone0.DisplayOptions,
            checked((ushort)(value ? word | bit : word & ~bit)));
    }

    public sbyte MapX { get; set; }

    public sbyte MapY { get; set; }

    public byte Facing { get; set; }

    public byte WallAhead { get; set; }

    public byte MapEvent { get; set; }

    public byte PreviousLocationType { get; set; }

    public byte InterfaceState { get; set; }

    public ReadOnlySpan<byte> Zone0 => zone0;

    public ReadOnlySpan<byte> Zone1 => zone1;

    public ReadOnlySpan<byte> Zone2 => zone2;

    // The original keeps one copy of each zone, read and written by the
    // scripts, the camp and the frame alike (types.pas:441-512). The
    // script memory is created over this storage, not from a copy.
    public Memory<byte> Zone0Storage => zone0;

    public Memory<byte> Zone1Storage => zone1;

    // The seven clock words, tick to year, at Zone 0 bytes 0x18C-0x199
    // (vars[$4BC6..$4BCC], gametime.pas:201-208; types.pas:473-478).
    public const int ClockOffset = KrynnWorldLayout.Zone0.Clock;

    public Memory<byte> ClockStorage =>
        zone0.AsMemory(
            ClockOffset,
            KrynnWorldLayout.Zone0.ClockWordCount * sizeof(ushort));

    public Memory<byte> Zone2Storage => zone2;

    public ReadOnlySpan<short> WallIds => wallIds;

    public ReadOnlySpan<short> WallSlots => wallSlots;

    public void ReplaceZones(
        ReadOnlySpan<byte> newZone0,
        ReadOnlySpan<byte> newZone1,
        ReadOnlySpan<byte> newZone2)
    {
        if (newZone0.Length != Zone0Length ||
            newZone1.Length != Zone1Length ||
            newZone2.Length != Zone2Length)
        {
            throw new ArgumentException(
                "Krynn world zones must preserve their source lengths.");
        }
        newZone0.CopyTo(zone0);
        newZone1.CopyTo(zone1);
        newZone2.CopyTo(zone2);
    }

    public void ReplaceWallSlots(
        ReadOnlySpan<short> newWallIds,
        ReadOnlySpan<short> newWallSlots)
    {
        if (newWallIds.Length != WallSlotCount ||
            newWallSlots.Length != WallSlotCount)
        {
            throw new ArgumentException(
                "Krynn world state requires exactly three wall slots.");
        }
        wallIds = newWallIds.ToArray();
        wallSlots = newWallSlots.ToArray();
    }

    private static ushort ReadWord(
        ReadOnlySpan<byte> zone,
        int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            zone.Slice(
                offset,
                sizeof(ushort)));

    private static void WriteWord(
        byte[] zone,
        int offset,
        ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone.AsSpan(
                offset,
                sizeof(ushort)),
            value);
}
