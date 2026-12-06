using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatPresentationCueService
{
    public CombatPresentationCue Create(
        CombatEncounterAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        CharacterId? actor = action.Decision.Intent is
            CombatAiIntent.Done or CombatAiIntent.Guard
            ? null
            : action.Actor;
        ushort? sound = action.Attack is { } attack
            ? attack.Hit
                ? KrynnSoundCommands.Hit
                : KrynnSoundCommands.Miss
            : action.Movement is not null
                ? KrynnSoundCommands.Step
                : null;
        return new(actor, sound);
    }
}
