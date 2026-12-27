using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The answer of a camp list on the vertical menu (parties, shop goods and the like).</summary>
public sealed partial class CampMenu
{
    private const int MessageRow = 24;
    private int coinResult;

    private static bool HasCoins(DeathKnightsCharacter character) =>
        character.Money.Steel > 0 || character.Money.Gems > 0 || character.Money.Jewelry > 0;

    private void CoinPicked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        coinResult = result.Key == 0 && result.Row is { } row ? row : -1;
        mode = Mode.Camp;
        Resume(canvas);
    }
}
