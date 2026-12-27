namespace ChampionsOfKrynn.Presentation.Shop;

/// <summary>The frame behind what a <see cref="ShopScreenSession"/> shows on the canvas.</summary>
public enum ShopLayer
{
    /// <summary>The scene picture and the party (charhlp.pas:DisplayNoncombatInterface, SHOP_TEMPLE).</summary>
    Scene,

    /// <summary>The window frame: the goods, the coins and the appraisal.</summary>
    Window,

    /// <summary>The window frame with the row divider: the temple's Heal list.</summary>
    ServiceList,

    /// <summary>The character view, which says its own frame.</summary>
    View,
}
