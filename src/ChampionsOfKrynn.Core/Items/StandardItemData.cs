namespace ChampionsOfKrynn.Core.Items;

/// <summary>
/// The first variant of an item record's last three bytes (types.pas:34-37).
/// <paramref name="Effect"/> is the raw <c>effect</c> byte: the source reads
/// it as an effect number, as a spell number with bit 7 for "pending scribe",
/// and as an alignment mask, depending on the item (combatai.pas:225,
/// 736-738). It holds Champions of Krynn's numbering, not the shared kinds;
/// the code that reads it translates with <c>FromChampions</c>.
/// </summary>
public sealed record StandardItemData(byte Charges, byte Effect, byte Special) : ItemVariant;
