namespace ChampionsOfKrynn.Presentation.MainMenu;

public enum StartupMenuMode
{
    MainMenu,
    CharacterCreation,
    ChoosePartyMember,
    ChooseSavedCharacter,
    ChoosePartySave,
    ChoosePartySaveSlot,
    ViewCharacter,
    ModifyCharacter,
    EnterModifiedName,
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
