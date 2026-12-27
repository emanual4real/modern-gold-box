using Krynn.Core.Knights;
using Krynn.Presentation;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:KnightPromotionMenu (1914-): the party menu's Knight Change Order, on the shared <see cref="KnightOrderScreen"/>.</summary>
public sealed partial class CampMenu
{
    private IEnumerable<bool> KnightOrderFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is null)
        {
            yield break;
        }
        if (BeginModal(new KnightOrderScreen(text, state.Interface, new KnightHost(state, frames)), canvas))
        {
            yield return true;
        }
    }

    private sealed class KnightHost(ICampState state, DkkFrames frames) : IKnightOrderHost
    {
        private DeathKnightsCharacter Member => state.Current!;

        public KnightPetition Petition => CharGenRules.Petition(Member);

        public string Name => Member.Identity.Name;

        public int KnightOrder => Member.Identity.KnightOrder;

        public void DrawWindow(IndexedCanvas canvas) =>
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);

        public void Advance() => CharGenRules.AdvanceKnightOrder(Member, state.BaseItems);
    }
}
