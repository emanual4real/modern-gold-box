namespace ChampionsOfKrynn.Presentation.MainMenu;

public enum StartupMenuMode
{
    MainMenu,
    /// <summary>Creating a character, on the shared screen.</summary>
    CharacterCreation,
    ChoosePartyMember,
    ChooseSavedCharacter,
    ChoosePartySave,
    ChoosePartySaveSlot,
    ViewCharacter,
    /// <summary>Modifying a character, on the shared screen.</summary>
    ModifyCharacter,
    ConfirmDrop,
    ConfirmCharacterSaveOverwrite,
    EnterCharacterSaveName,
    ConfirmPartySaveOverwrite,
    /// <summary>Training, on the shared screen (<see cref="StartupMenuSession.PartyScreen"/>).</summary>
    Training,
    ChooseLevelUpSpell,
    /// <summary>A knight's petition, on the shared screen.</summary>
    KnightOrder,
    ConfirmExit,
    Adventure,
}
