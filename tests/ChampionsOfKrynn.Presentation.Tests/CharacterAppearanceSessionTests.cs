using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CharacterAppearanceSessionTests
{
    [Fact]
    public void PartsAndColorsUseSourceKeepAndExitSemantics()
    {
        // chargen.pas:1405-1477, gdconsts.pas:287-291.
        var character = CreateCharacter();
        var session = new CharacterAppearanceSession(character);

        session.Activate();
        session.Activate();
        var head = character.Appearance.IconHead;
        session.Activate();
        Assert.Equal(
            checked((byte)((head + 1) % 14)),
            character.Appearance.IconHead);
        session.MoveSelection(2);
        session.Activate();
        Assert.Equal(
            CharacterAppearanceMode.Parts,
            session.Mode);
        session.Cancel();

        session.MoveSelection(1);
        session.Activate();
        session.Activate();
        var weaponLow =
            character.Appearance.IconColors[5] & 0x0F;
        session.Type('N');
        Assert.Equal(
            checked((byte)((weaponLow + 1) & 0x0F)),
            character.Appearance.IconColors[5] & 0x0F);
        session.Type('E');
        Assert.Equal(
            weaponLow,
            character.Appearance.IconColors[5] & 0x0F);
    }

    [Fact]
    public void ExitPromptsForAcceptanceAndDefaultsToNo()
    {
        var character = CreateCharacter();
        var session = new CharacterAppearanceSession(character);

        session.MoveSelection(4);
        session.Activate();

        Assert.Equal(
            CharacterAppearanceMode.Confirmation,
            session.Mode);
        Assert.Equal(1, session.Selection);
        session.Type('Y');
        Assert.True(session.Completed);
    }

    internal static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Test",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        CharacterIconRules.SetDefault(character);
        return character;
    }
}
