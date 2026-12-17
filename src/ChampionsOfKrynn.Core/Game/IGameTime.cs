using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Game;

/// <summary>
/// GameTime.AdvanceTime (gametime.pas:195-210): advances the game clock and
/// everything that time drives, not only the clock.
/// </summary>
public interface IGameTime
{
    GameClock Clock { get; }

    CampTimeAdvance AdvanceTime(byte amount, GameClockUnit unit);
}
