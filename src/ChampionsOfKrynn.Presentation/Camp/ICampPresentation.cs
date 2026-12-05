using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Camp;

public interface ICampPresentation
{
    void WriteResult(CampCommandResult result);

    void WriteCharacter(Character character);

    void WriteRestResult(CampRestResult result);

    void WriteSpellCompletions(
        IReadOnlyList<CampSpellCompletion> completions,
        Party party);

    void WriteCastResult(CampCastResult result);

    void WriteSpellPresentationEvents(
        IReadOnlyList<SpellPresentationEvent>? events);

    void WriteSpellActivityResult(
        string activity,
        bool succeeded,
        string? failureReason = null);

    void WriteFixResult(CampFixResult result);

    void WriteExpiredEffects(
        IReadOnlyList<AgedEffect> expiredEffects);

    void WriteNaturalHealing(
        IReadOnlyList<NaturalHealing> healing,
        Party party);

    void WriteMessage(string message);
}
