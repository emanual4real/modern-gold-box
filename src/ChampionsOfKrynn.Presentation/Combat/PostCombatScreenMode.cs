namespace ChampionsOfKrynn.Presentation.Combat;

public enum PostCombatScreenMode
{
    /// <summary>
    /// The NPCs' share notices (postcbt.pas:NpcTreasureShare, lines
    /// 597-614); shown only when an NPC took a share.
    /// </summary>
    NpcShare,

    /// <summary>The outcome summary (postcbt.pas:PostCombatSummary).</summary>
    Summary,

    /// <summary>
    /// The View/Take/Pool/Share/Detect/Exit menu (postcbt.pas:LootMenu).
    /// </summary>
    Menu,

    /// <summary>
    /// The Money/Items/Exit menu when both are left
    /// (postcbt.pas:LootTakeMenu, lines 415-431).
    /// </summary>
    TakeKind,

    /// <summary>The list of coin types left (money.pas:TakeMoneyMenu).</summary>
    TakeCoin,

    /// <summary>The amount prompt for the chosen coin type.</summary>
    TakeAmount,

    /// <summary>The treasure item list (postcbt.pas:LootTakeItemMenu).</summary>
    TakeItem,

    /// <summary>The current character's sheet (viewchar.pas:ViewCharMenu).</summary>
    View,

    /// <summary>
    /// The question when treasure is left (postcbt.pas:LootMenu, lines
    /// 487-498).
    /// </summary>
    ConfirmLeave,

    /// <summary>
    /// The game-over message for a destroyed party (postcbt.pas:PostCombat,
    /// lines 684-692).
    /// </summary>
    PartyDestroyed,
}
