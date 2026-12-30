using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed record StartupMenuServices(
    Func<Character, string, bool, string> SaveCharacter,
    Action<Character, string> DeleteCharacter,
    Func<IReadOnlyList<string>> DiscoverCharacters,
    Func<Party, string, PartyAdditionFailure> AddCharacter,
    Func<CampSession, char, bool, string> SaveParty,
    Func<IReadOnlyList<char>> DiscoverPartySaves,
    Func<char, CampSession> LoadParty,
    Func<string, string>? SavedCharacterDisplayName = null,
    Func<bool>? MouseOn = null,
    Action<bool>? SwitchMouse = null);
