namespace ChampionsOfKrynn.Core.Game;

using System.Buffers.Binary;

public sealed class KrynnWorldState
{
    public const int Zone0Length = 2_048;
    public const int Zone1Length = 2_048;
    public const int Zone2Length = 1_024;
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

    public bool IsRestored { get; private set; }

    public byte GeoMapId =>
        (byte)ReadWord(zone0, 0x18A);
    public int OverlandX =>
        ReadWord(zone0, 0x186);
    public int OverlandY =>
        ReadWord(zone0, 0x188);

    public bool View3D =>
        ReadWord(zone0, 0x1CC) != 0;

    /// <summary>
    /// c_gbvm.pas:ANTI_MAGIC ($4BE5): nonzero where magic is forbidden;
    /// eclmenu.pas:286 clears it when the area changes.
    /// </summary>
    public bool AntiMagic =>
        ReadWord(zone0, 0x1CA) != 0;

    public bool AreaLocked =>
        ReadWord(zone0, 0x1F6) != 0;

    /// <summary>
    /// zone0^.wildOn ($3EE, types.pas:503-504; GBVM word $4CF7): nonzero
    /// while the overland map menu may be shown (explore.pas:420). The
    /// overland script (ECL1 #16) sets it at its initial entry and clears
    /// it before each NEWECL into a town or dungeon.
    /// </summary>
    public bool WildernessOn =>
        ReadWord(zone0, 0x3EE) != 0;

    public byte FacingOffset =>
        unchecked((byte)ReadWord(zone0, 0x3FE));

    public byte PreviousEclId =>
        (byte)ReadWord(zone0, 0x1E4);

    public ushort BankFlag =>
        ReadWord(zone0, 0x3F0);

    public byte Difficulty =>
        unchecked((byte)ReadWord(zone0, 0x3E8));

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
    {
        if (robeOrder == 0)
        {
            return 0;
        }

        var bonus = ReadWord(
            zone0,
            0x3F0 + robeOrder * sizeof(ushort));
        return bonus is <= 2
            ? (byte)bonus
            : (byte)0;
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
            zone0.AsSpan(0x3E8, sizeof(ushort)),
            value);
    }

    public byte GameDelay =>
        (byte)ReadWord(zone0, 0x1F8);

    public void SetGameDelay(byte value)
    {
        if (value > 9)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Game delay must be between 0 and 9.");
        }
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone0.AsSpan(0x1F8, sizeof(ushort)),
            value);
    }

    public void SetPreviousEclId(byte value) =>
        WriteWord(zone0, 0x1E4, value);

    public bool AttackedAlly =>
        ReadWord(zone1, 0x666) != 0;

    public void SetAttackedAlly(bool value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            zone1.AsSpan(0x666, sizeof(ushort)),
            value ? (ushort)1 : (ushort)0);

    public ushort EncounterDistance =>
        ReadWord(zone1, 0x582);

    public ushort EncounterMorale =>
        ReadWord(zone1, 0x58C);

    public ushort CombatResult =>
        ReadWord(zone1, 0x58E);

    public ushort MonstersDefeated =>
        ReadWord(zone1, 0x590);

    public byte MoveLocked =>
        (byte)ReadWord(zone1, 0x592);

    public ushort SearchFlags =>
        ReadWord(zone1, 0x594);

    public byte SurpriseMask =>
        (byte)ReadWord(zone1, 0x596);

    public byte PartyMovementModifier =>
        unchecked((byte)ReadWord(zone1, 0x6E4));

    public void SetEncounterDistance(ushort value) =>
        WriteWord(zone1, 0x582, value);

    public void SetEncounterMorale(ushort value) =>
        WriteWord(zone1, 0x58C, value);

    public void SetCombatResult(ushort value) =>
        WriteWord(zone1, 0x58E, value);

    public void SetMonstersDefeated(ushort value) =>
        WriteWord(zone1, 0x590, value);

    public void SetMoveLocked(byte value) =>
        WriteWord(zone1, 0x592, value);

    public void SetSearchFlags(ushort value) =>
        WriteWord(zone1, 0x594, value);

    public void SetSurpriseMask(byte value) =>
        WriteWord(zone1, 0x596, value);

    public void SetPartyMovementModifier(byte value) =>
        WriteWord(zone1, 0x6E4, value);

    public ushort RestPeriod =>
        ReadWord(zone1, 0x5A4);

    public ushort RestInterruptChance =>
        ReadWord(zone1, 0x5A6);

    public void SetRestInterruption(
        ushort period,
        ushort chance)
    {
        WriteWord(zone1, 0x5A4, period);
        WriteWord(zone1, 0x5A6, chance);
    }

    public ushort TopJunction(int index)
    {
        if (index is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        return ReadWord(zone0, 0x3F2 + index * sizeof(ushort));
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
        return ReadWord(zone0, 0x3F8 + index * sizeof(ushort));
    }

    public void AdvanceTopJunctions()
    {
        AdvanceTopJunction(0, 8);
        AdvanceTopJunction(1, 1);
        AdvanceTopJunction(2, 6);
    }

    private void AdvanceTopJunction(int index, ushort limit)
    {
        var counter = 0x3F8 + index * sizeof(ushort);
        var phase = 0x3F2 + index * sizeof(ushort);
        var count = ReadWord(zone0, counter);
        if (count < limit)
        {
            WriteWord(
                zone0,
                counter,
                unchecked((ushort)(count + 1)));
            return;
        }
        var current = ReadWord(zone0, phase);
        WriteWord(
            zone0,
            phase,
            current >= 3
                ? (ushort)0
                : (ushort)(current + 1));
        WriteWord(zone0, counter, 0);
    }

    private void WriteTopJunction(
        int index,
        ushort phase)
    {
        WriteWord(
            zone0,
            0x3F2 + index * sizeof(ushort),
            phase);
    }

    public bool PicturesEnabled =>
        (ReadWord(zone0, 0x1FE) &
         2) != 0;

    public bool AnimationsEnabled =>
        (ReadWord(zone0, 0x1FE) &
         1) != 0;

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
    public const int ClockOffset = 0x18C;

    public Memory<byte> ClockStorage =>
        zone0.AsMemory(ClockOffset, 7 * sizeof(ushort));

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
