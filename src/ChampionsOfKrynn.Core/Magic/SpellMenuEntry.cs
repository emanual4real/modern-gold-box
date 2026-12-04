using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellMenuEntry(
    SpellId Spell,
    Item? SourceItem = null,
    byte? SourceSlot = null,
    bool Pending = false);
