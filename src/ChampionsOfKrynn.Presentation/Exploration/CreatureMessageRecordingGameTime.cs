using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// Passes GameTime.AdvanceTime (gametime.pas:195-210) on to the game-time
/// owner and queues the messages the effect handlers printed
/// (CampTimeAdvance.Messages), so exploration moves, Look and the ECL CLOCK
/// opcode show them.
/// </summary>
internal sealed class CreatureMessageRecordingGameTime(
    IGameTime inner,
    Queue<CreatureMessage> messages) : IGameTime
{
    private readonly IGameTime inner =
        inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly Queue<CreatureMessage> messages =
        messages ?? throw new ArgumentNullException(nameof(messages));

    public GameClock Clock => inner.Clock;

    public CampTimeAdvance AdvanceTime(byte amount, GameClockUnit unit)
    {
        var advance = inner.AdvanceTime(amount, unit);
        foreach (var message in advance.Messages)
        {
            messages.Enqueue(message);
        }

        return advance;
    }
}
