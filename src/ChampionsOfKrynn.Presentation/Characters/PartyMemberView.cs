using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>A CoK character as the shared party list shows it (charhlp.pas:DisplayParty, DisplayCreatureName, PrintArmorClass, PrintHitPoints).</summary>
/// <remarks>The armor class is the one the last equipment recalculation stored, else the base one, as the port's roster has always shown it.</remarks>
public sealed class PartyMemberView(Character character) : IPartyMember
{
    public Character Character { get; } = character ?? throw new ArgumentNullException(nameof(character));

    public string Name => Character.Identity.Name;

    public bool InPlay => Character.InPlay;

    public bool ReadyToTrain => CharacterTrainingService.IsReadyToTrain(Character);

    public bool IsOpponent => false;

    public int CurrentHitPoints => Character.CurrentHitPoints;

    public int MaximumHitPoints => Character.MaximumHitPoints;

    public int ArmorClass => Character.Runtime.FrontArmorClass ?? Character.Progression.BaseArmorClass;
}
