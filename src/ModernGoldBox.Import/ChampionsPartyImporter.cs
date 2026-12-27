using ModernGoldBox.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Import;

namespace ModernGoldBox.Import;

/// <summary>
/// Lets Death Knights of Krynn read Champions of Krynn's JSON slot saves and character files (the port's own formats;
/// the original DOS files are not read, user decision 2026-12-21).
/// </summary>
/// <param name="itemTable">When given, an imported character's derived values are worked out again (see <see cref="ChampionsCharacterImporter"/>).</param>
public sealed class ChampionsPartyImporter(BaseItemTable? itemTable = null) : IForeignPartyImporter
{
    private readonly ChampionsCharacterImporter importer = new(itemTable);

    public string GameId => KrynnSaveFileCodec.GameId;

    public string CharacterSuffix => KrynnSaveFileNames.CharacterSuffix;

    public string CharacterFileName(string stem) => KrynnSaveFileNames.Character(stem);

    public ImportedParty ImportSave(ReadOnlySpan<byte> data) =>
        importer.ImportParty(new KrynnSaveFileCodec().Read(data));

    public ImportedCharacter ImportCharacter(ReadOnlySpan<byte> data) =>
        importer.ImportCharacter(new KrynnCharacterFileCodec().Read(data));
}
