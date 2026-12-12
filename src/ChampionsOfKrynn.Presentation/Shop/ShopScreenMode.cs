namespace ChampionsOfKrynn.Presentation.Shop;

public enum ShopScreenMode
{
    /// <summary>The Buy/View/Take/Pool/Share/Appraise/Exit menu.</summary>
    Menu,

    /// <summary>The vertical list of goods with prices.</summary>
    Buy,

    /// <summary>The character sheet of the current character.</summary>
    View,

    /// <summary>The list of pooled coin types to take from.</summary>
    TakeCoin,

    /// <summary>The amount prompt for the chosen coin type.</summary>
    TakeAmount,

    /// <summary>The gem and jewelry collection with its menu.</summary>
    Appraise,

    /// <summary>The value of one gem or jewel with Sell (and Keep).</summary>
    AppraiseAction,

    /// <summary>The shopkeeper's question when money is left behind.</summary>
    ConfirmLeave,

    /// <summary>The temple's Heal menu (temple.pas:HealMenu).</summary>
    Heal,
}
