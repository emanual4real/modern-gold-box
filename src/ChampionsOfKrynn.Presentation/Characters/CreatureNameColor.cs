using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>
/// The colour a creature's name is drawn in (charhlp.pas:1004-1018
/// DisplayCreatureName): light red out of play, yellow for the enemy side in
/// combat, else light cyan.
/// </summary>
public static class CreatureNameColor
{
    private const byte LightCyan = 11;
    private const byte LightRed = 12;
    private const byte LightMagenta = 13;
    private const byte Yellow = 14;

    public static byte For(bool inPlay, bool enemyInCombat, bool readyToTrain)
    {
        if (!inPlay)
        {
            return LightRed;
        }
        if (enemyInCombat)
        {
            return Yellow;
        }

        // PORT DEFECT: user override, DKK behaviour (DKK
        // charhlp.pas:1039-1053): light magenta when a level can be
        // trained; CoK charhlp.pas:1004-1018 draws light cyan. The port
        // tests this as it draws, where DKK keeps a flag.
        return readyToTrain ? LightMagenta : LightCyan;
    }

    public static byte For(Character character, bool enemyInCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        return For(
            character.InPlay,
            enemyInCombat,
            CharacterTrainingService.IsReadyToTrain(character));
    }

    /// <summary>For a message that carries only the creature's name.</summary>
    public static byte ForName(IEnumerable<Character> members, string name)
    {
        ArgumentNullException.ThrowIfNull(members);
        var character = members.FirstOrDefault(
            member => member.Identity.Name == name);
        return character is null ? LightCyan : For(character);
    }
}
