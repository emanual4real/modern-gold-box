using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// Each named world word has one byte offset, one GBVM address and one
/// property over the same storage. Addresses come from c_gbvm.pas:11-18 and
/// the vars[...] subscripts the Pascal units use; offsets are
/// (address - base) * 2.
/// </summary>
public sealed class KrynnWorldLayoutTests
{
    [Theory]
    // c_gbvm.pas GEO_MAP_ID, ANTI_MAGIC, VIEW_3D, PARTY_SIZE.
    [InlineData(0x4BC5, 0x18A)]
    [InlineData(0x4BE5, 0x1CA)]
    [InlineData(0x4BE6, 0x1CC)]
    [InlineData(0x7F3E, 0x67C)]
    // camp.pas:864 and :879 difficulty is vars[$4CF4].
    [InlineData(0x4CF4, 0x3E8)]
    // camp.pas:360-365: vars[robeOrder + $4CF8] is bankFlag, topJunction0...
    [InlineData(0x4CF8, 0x3F0)]
    [InlineData(0x4CF9, 0x3F2)]
    public void AddressesMatchTheSourceSubscripts(int address, int offset)
    {
        var zone = address >= GbvmMemory.Zone1Base
            ? KrynnWorldLayout.Zone1Address(offset)
            : KrynnWorldLayout.Zone0Address(offset);

        Assert.Equal(address, zone);
    }

    [Fact]
    public void RegistersAreTheLayoutAddresses()
    {
        Assert.Equal(0x4BE5, KrynnZone0Registers.AntiMagic);
        Assert.Equal(0x4BE6, KrynnZone0Registers.View3D);
        Assert.Equal(0x4CF4, KrynnZone0Registers.Difficulty);
        Assert.Equal(0x7F3E, KrynnZone1Registers.PartySize);
        Assert.Equal(0x4BC3, GbvmOverlandPosition_PartyX());
    }

    [Fact]
    public void WorldPropertiesReadWhatScriptsWriteAtTheirAddresses()
    {
        var world = new KrynnWorldState();
        var memory = new GbvmMemory(
            world.Zone0Storage,
            world.Zone1Storage,
            world.Zone2Storage);

        memory.WriteWord(KrynnZone0Registers.AntiMagic, 1);
        memory.WriteWord(KrynnZone0Registers.AreaLock, 1);
        memory.WriteWord(KrynnZone0Registers.WildOn, 1);
        memory.WriteWord(KrynnZone0Registers.FacingOffset, 6);
        memory.WriteWord(KrynnZone0Registers.Difficulty, 4);
        memory.WriteWord(KrynnZone0Registers.GameDelay, 7);
        memory.WriteWord(KrynnZone0Registers.BankFlag, 0x55);
        memory.WriteWord(KrynnZone1Registers.EncounterDistance, 11);
        memory.WriteWord(KrynnZone1Registers.EncounterMorale, 12);
        memory.WriteWord(KrynnZone1Registers.CombatResult, 13);
        memory.WriteWord(KrynnZone1Registers.MonstersDefeated, 14);
        memory.WriteWord(KrynnZone1Registers.MoveLocked, 15);
        memory.WriteWord(KrynnZone1Registers.SearchFlags, 16);
        memory.WriteWord(KrynnZone1Registers.SurpriseMask, 17);
        memory.WriteWord(KrynnZone1Registers.PartyMovementModifier, 18);
        memory.WriteWord(KrynnZone1Registers.PartyThac0Modifier, 0xFFFE);
        memory.WriteWord(KrynnZone1Registers.MonsterThac0Modifier, 3);
        memory.WriteWord(KrynnZone1Registers.AttackedAlly, 1);

        Assert.True(world.AntiMagic);
        Assert.True(world.AreaLocked);
        Assert.True(world.WildernessOn);
        Assert.Equal(6, world.FacingOffset);
        Assert.Equal(4, world.Difficulty);
        Assert.Equal(7, world.GameDelay);
        Assert.Equal(0x55, world.BankFlag);
        Assert.Equal(11, world.EncounterDistance);
        Assert.Equal(12, world.EncounterMorale);
        Assert.Equal(13, world.CombatResult);
        Assert.Equal(14, world.MonstersDefeated);
        Assert.Equal(15, world.MoveLocked);
        Assert.Equal(16, world.SearchFlags);
        Assert.Equal(17, world.SurpriseMask);
        Assert.Equal(18, world.PartyMovementModifier);
        Assert.Equal((-2, 3), (world.ZoneThac0.Party, world.ZoneThac0.Monsters));
        Assert.True(world.AttackedAlly);
    }

    [Fact]
    public void ScriptsReadWhatWorldSettersWrite()
    {
        var world = new KrynnWorldState();
        var memory = new GbvmMemory(
            world.Zone0Storage,
            world.Zone1Storage,
            world.Zone2Storage);

        world.SetGameDelay(9);
        world.SetDifficulty(5);
        world.SetAttackedAlly(true);
        world.SetMoveLocked(255);
        world.SetEncounterDistance(30);
        world.SetRestInterruption(3, 50);
        world.SetPreviousEclId(8);

        Assert.Equal(9, memory.ReadWord(KrynnZone0Registers.GameDelay));
        Assert.Equal(5, memory.ReadWord(KrynnZone0Registers.Difficulty));
        Assert.Equal(1, memory.ReadWord(KrynnZone1Registers.AttackedAlly));
        Assert.Equal(255, memory.ReadWord(KrynnZone1Registers.MoveLocked));
        Assert.Equal(30, memory.ReadWord(KrynnZone1Registers.EncounterDistance));
        Assert.Equal(3, memory.ReadWord(KrynnWorldLayout.Zone1Address(KrynnWorldLayout.Zone1.RestPeriod)));
        Assert.Equal(50, memory.ReadWord(KrynnWorldLayout.Zone1Address(KrynnWorldLayout.Zone1.RestInterruptChance)));
        Assert.Equal(8, memory.ReadWord(KrynnWorldLayout.Zone0Address(KrynnWorldLayout.Zone0.PreviousEcl)));
    }

    private static int GbvmOverlandPosition_PartyX() =>
        ChampionsOfKrynn.Formats.Maps.GbvmOverlandPosition.PartyXAddress;
}
