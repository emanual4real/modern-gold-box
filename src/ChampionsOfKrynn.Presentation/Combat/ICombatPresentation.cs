using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Combat;

public interface ICombatPresentation
{
    void WriteRound(CombatRoundResult result);

    void WriteAttack(CombatAttackResult result);

    void WriteSpellEvents(
        IReadOnlyList<SpellPresentationEvent>? events);

    void WriteDecision(CombatAiDecision decision);

    void WriteEncounter(CombatEncounterResult result);

    void WriteEnd(CombatEndResult result);
}
