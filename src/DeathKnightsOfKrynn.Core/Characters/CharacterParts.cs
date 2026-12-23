namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>A part of a character that is changed in place and copied on request (<see cref="Clone"/>).</summary>
public interface ICharacterPart<T> where T : class
{
    /// <summary>A copy that shares nothing changeable with the original.</summary>
    T Clone();
}

public static class CharacterPartExtensions
{
    /// <summary>A copy of the part with the edit applied, for a value built from another and not written back to the same place.</summary>
    public static T With<T>(this T part, Action<T> edit) where T : class, ICharacterPart<T>
    {
        var copy = part.Clone();
        edit(copy);
        return copy;
    }
}

public sealed partial class Identity : ICharacterPart<Identity> { public Identity Clone() => (Identity)MemberwiseClone(); }

public sealed partial class AbilityScore : ICharacterPart<AbilityScore> { public AbilityScore Clone() => (AbilityScore)MemberwiseClone(); }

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

public sealed partial class Item : ICharacterPart<Item>
{
    public Item Clone()
    {
        var copy = (Item)MemberwiseClone();
        copy.NameIds = [.. NameIds];
        copy.ScrollSpells = ScrollSpells is null ? null : [.. ScrollSpells.Select(s => s.Clone())];
        return copy;
    }
}

public sealed partial class Effect : ICharacterPart<Effect> { public Effect Clone() => (Effect)MemberwiseClone(); }
