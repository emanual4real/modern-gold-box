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

    public static byte Resolve(
        byte baseId,
        byte iconSize,
        byte frameOffset)
    {
        if (iconSize is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(
                nameof(iconSize),
                iconSize,
                "Party icon size must be 1 or 2.");
        }
        if (frameOffset is not (0 or 128))
        {
            throw new ArgumentOutOfRangeException(
                nameof(frameOffset),
                frameOffset,
                "Party sprite frame offset must be 0 or 128.");
        }

        return checked((byte)(
            baseId +
            (iconSize == 2 ? 64 : 0) +
            frameOffset));
    }
}
