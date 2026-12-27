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
    /// The treasure menu and its Take menus, on the shared TreasureScreen
    /// (postcbt.pas:LootMenu and LootTakeMenu, money.pas:TakeMoneyMenu).
    /// </summary>
    Treasure,

    /// <summary>The current character's sheet (viewchar.pas:ViewCharMenu).</summary>
    View,

    /// <summary>
    /// The game-over message for a destroyed party (postcbt.pas:PostCombat,
    /// lines 684-692).
    /// </summary>
    PartyDestroyed,
}
