namespace ChampionsOfKrynn.Presentation.Combat;

public static class CombatPartySpriteIdResolver
{
    /// <summary>
    /// Whether a party member's combat icon is its creature picture, not a
    /// head and body built from its appearance. A member added from a
    /// creature (ADD NPC, saveload.pas:AddCreatureToParty, line 590)
    /// takes its icon from CPIC with its creature ID; a player character's
    /// icon is built from the head, body and size of its appearance. A
    /// creature record has no icon size (0), so a member with a creature ID
    /// and no icon size is the first kind.
    /// </summary>
    public static bool UsesCreaturePicture(
        byte iconSize,
        byte creatureId) =>
        iconSize == 0 && creatureId != 0;
}
