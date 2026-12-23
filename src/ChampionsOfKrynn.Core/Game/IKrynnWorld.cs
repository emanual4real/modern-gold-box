namespace ChampionsOfKrynn.Core.Game;

/// <summary>
/// The persistent world state that the camp, the clock and the screens use,
/// by name. It has no offsets, addresses or zone bytes: the owner of the
/// storage (<c>KrynnWorldState</c> in the formats project) maps each name to
/// the source's zone words (types.pas:441-512).
/// </summary>
public interface IKrynnWorld
{
    /// <summary>
    /// The storage of the seven clock words, tick to year
    /// (gametime.pas:201-208), which <see cref="GameClock"/> binds to. It is
    /// passed through unread.
    /// </summary>
    Memory<byte> ClockStorage { get; }

    /// <summary>GDVars.gameDelay, 0 (fastest) to 9 (slowest) (camp.pas:892-908).</summary>
    byte GameDelay { get; }

    void SetGameDelay(byte value);

    /// <summary>The difficulty word (camp.pas:864-879).</summary>
    byte Difficulty { get; }

    void SetDifficulty(byte value);

    /// <summary>Steps the top-border ornaments (gametime.pas:46-75).</summary>
    void AdvanceTopJunctions();

    /// <summary>The three top-border phases.</summary>
    (int First, int Second, int Third) TopJunctions { get; }

    /// <summary>The bonus spells of a mage robe order (camp.pas:360-365).</summary>
    byte MageRobeBonusSpells(byte robeOrder);

    /// <summary>
    /// The phase of a mage robe order's moon, zone0^.vars[robeOrder + $4CF8]
    /// (charhlp.pas:1501-1508); 0 for no order.
    /// </summary>
    byte RobeMoonPhase(byte robeOrder);

    /// <summary>The ticks between rest-interruption checks.</summary>
    ushort RestPeriod { get; }

    /// <summary>The chance of a rest interruption, in percent.</summary>
    ushort RestInterruptChance { get; }

    /// <summary>Nonzero where magic is forbidden.</summary>
    bool AntiMagic { get; }

    bool View3D { get; }

    /// <summary>Nonzero: no automap and no coordinates in this area.</summary>
    bool AreaLocked { get; }

    sbyte MapX { get; }

    sbyte MapY { get; }

    byte Facing { get; }

    byte FacingOffset { get; }

    /// <summary>The script the party returns to.</summary>
    byte PreviousEclId { get; }
}
