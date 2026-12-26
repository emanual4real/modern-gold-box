using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Characters;

public sealed partial class Identity : ICharacterPart<Identity> { public Identity Clone() => (Identity)MemberwiseClone(); }

public sealed partial class Progression : ICharacterPart<Progression>
{
    public Progression Clone()
    {
        var copy = (Progression)MemberwiseClone();
        copy.ClassLevels = [.. ClassLevels];
        copy.OldClassLevels = [.. OldClassLevels];
        return copy;
    }
}

public sealed partial class HitPoints : ICharacterPart<HitPoints> { public HitPoints Clone() => (HitPoints)MemberwiseClone(); }

public sealed partial class Money : ICharacterPart<Money> { public Money Clone() => (Money)MemberwiseClone(); }

public sealed partial class AttackProfile : ICharacterPart<AttackProfile> { public AttackProfile Clone() => (AttackProfile)MemberwiseClone(); }

public sealed partial class CombatStats : ICharacterPart<CombatStats>
{
    public CombatStats Clone()
    {
        var copy = (CombatStats)MemberwiseClone();
        copy.Unarmed = [.. Unarmed.Select(a => a.Clone())];
        copy.Current = [.. Current.Select(a => a.Clone())];
        copy.SavingThrows = [.. SavingThrows];
        copy.ThiefSkills = [.. ThiefSkills];
        return copy;
    }
}

public sealed partial class Appearance : ICharacterPart<Appearance>
{
    public Appearance Clone()
    {
        var copy = (Appearance)MemberwiseClone();
        copy.IconColors = [.. IconColors];
        return copy;
    }
}

public sealed partial class MemorizedSpell : ICharacterPart<MemorizedSpell> { public MemorizedSpell Clone() => (MemorizedSpell)MemberwiseClone(); }

public sealed partial class SpellBlock : ICharacterPart<SpellBlock>
{
    public SpellBlock Clone() => new(
        [.. Memorized.Select(m => m.Clone())],
        [.. Known],
        [.. Slots.Select(row => (IReadOnlyList<byte>)[.. row])]);
}

public sealed partial class ScrollSpell : ICharacterPart<ScrollSpell> { public ScrollSpell Clone() => (ScrollSpell)MemberwiseClone(); }

public sealed partial class Item : ICharacterPart<Item>, ModernGoldBox.Core.Combat.IEffectItem, ModernGoldBox.Core.Items.IStackableItem
{
    int ModernGoldBox.Core.Items.IStackableItem.NameKey => NameIds[0] | (NameIds[1] << 8) | (NameIds[2] << 16);

    byte ModernGoldBox.Core.Items.IStackableItem.BaseType => Type;

    public Item Clone()
    {
        var copy = (Item)MemberwiseClone();
        copy.NameIds = [.. NameIds];
        copy.ScrollSpells = ScrollSpells is null ? null : [.. ScrollSpells.Select(s => s.Clone())];
        return copy;
    }
}
