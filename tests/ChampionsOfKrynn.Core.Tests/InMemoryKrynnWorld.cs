using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Game;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// A world with named values and no zone bytes, for tests of the camp. The
/// real zone mapping is tested in the formats project.
/// </summary>
internal sealed class InMemoryKrynnWorld : IKrynnWorld
{
    public Memory<byte> ClockStorage { get; } = new byte[14];
    public byte GameDelay { get; private set; }
    public byte Difficulty { get; private set; }
    public int TopJunctionAdvances { get; private set; }
    public (int First, int Second, int Third) TopJunctions { get; } = (2, 2, 2);
    public ushort RestPeriod { get; private set; }
    public ushort RestInterruptChance { get; private set; }
    public bool AntiMagic { get; set; }
    public bool View3D { get; set; }
    public bool AreaLocked { get; set; }
    public sbyte MapX { get; set; }
    public sbyte MapY { get; set; }
    public byte Facing { get; set; }
    public byte FacingOffset { get; set; }
    public byte PreviousEclId { get; set; }

    public static InMemoryKrynnWorld AdoptNewGame(CampSession camp) =>
        (InMemoryKrynnWorld)camp.AdoptNewGameWorld(new InMemoryKrynnWorld());

    public void SetGameDelay(byte value) => GameDelay = value;

    public void SetDifficulty(byte value) => Difficulty = value;

    public void AdvanceTopJunctions() => TopJunctionAdvances++;

    public byte MageRobeBonusSpells(byte robeOrder) => 0;

    /// <summary>Every robe order's moon phase; 1 changes no caster level, so spell tests are unaffected.</summary>
    public byte MoonPhase { get; set; } = 1;

    public byte RobeMoonPhase(byte robeOrder) => robeOrder == 0 ? (byte)0 : MoonPhase;

    public void SetRestInterruption(ushort period, ushort chance)
    {
        RestPeriod = period;
        RestInterruptChance = chance;
    }
}
