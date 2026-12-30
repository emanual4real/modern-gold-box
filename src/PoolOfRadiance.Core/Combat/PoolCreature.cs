using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>A Pool of Radiance creature in a fight, as the shared fight and effect rules see it.</summary>
public sealed class PoolCreature(PoolCharacter character) : CombatCreature(character), IGoldBoxEffectSubject
{
    private const byte GiantClass = 0x08;

    // POOLVARS.PAS: an armor class is stored as 60 less the one shown.
    private const int ArmorClassOffset = 60;

    public PoolCharacter Member => (PoolCharacter)Character;

    /// <summary>+$10D: it still takes part in the fight, which the status holds.</summary>
    public bool InPlay => Member.Status is CreatureStatus.Okay or CreatureStatus.Animated;

    /// <summary>RES12.PAS:610-619 with POOLVARS.PAS, HelplessAffects: asleep, held and the like.</summary>
    public bool IsHeld =>
        new byte[] { 0x1F, 0x33, 0x34, 0x35 }.Any(number => PoolEffectEngine.Affect(this, number) is not null);

    /// <summary>The effect that aged the creature has not yet been reckoned with.</summary>
    public bool AgedSinceFight { get; set; }

    IReadOnlyList<Effect> IEffectSubject.Effects
    {
        get => Member.Effects;
        set => Member.ReplaceEffects(value);
    }

    // Pool of Radiance has no magic resistance byte; its monsters have effects 105 and 106 instead.
    byte IEffectSubject.SpellResistance => 0;

    bool IEffectSubject.OnlyGoesDown => false;

    bool IEffectSubject.IsAnimatedMember => Member.Npc == 0xB3;

    CreatureStatus IHealable.Status
    {
        get => Member.Status;
        set => Member.Status = value;
    }

    // OVL12.PAS:214-231: whether the creature still takes part (Flag10D), which the status holds.
    bool IHealable.InPlay
    {
        get => InPlay;
        set { }
    }

    byte IHealable.HitPoints
    {
        get => Member.CurrentHitPoints;
        set => Member.CurrentHitPoints = value;
    }

    byte IHealable.MaximumHitPoints => Member.MaximumHitPoints;

    bool IGoldBoxEffectSubject.IsElf => Member.Race == Race.Elf;

    bool IGoldBoxEffectSubject.IsMonster => Member.Race == Race.Monster;

    int IGoldBoxEffectSubject.Alignment => (int)Member.Alignment;

    // DECIDED (user, 2026-12-27): DKK's ranger bonus is against the kind flag $08. This game keeps a creature type in
    // its place (POOLVARS.PAS:759-761): the humanoid monsters, the giants and the trolls, AD&D's giant class.
    byte IGoldBoxEffectSubject.TypeFlags => Member.CreatureType is 1 or 2 or 10 ? GiantClass : (byte)0;

    byte IGoldBoxEffectSubject.ImmunityFlags => 0;

    byte IGoldBoxEffectSubject.Npc
    {
        get => Member.Npc;
        set => Member.Npc = value;
    }

    bool IGoldBoxEffectSubject.QuickFight
    {
        get => Member.QuickFight;
        set => Member.QuickFight = value;
    }

    ushort IGoldBoxEffectSubject.Age
    {
        get => (ushort)Math.Clamp(Member.Age, 0, ushort.MaxValue);
        set => Member.Age = value;
    }

    int IGoldBoxEffectSubject.HighestLevel => Member.HighestLevel;

    void IGoldBoxEffectSubject.ForgetPendingSpells()
    {
        for (var slot = 0; slot < Member.MemorizedSpells.Length; slot++)
        {
            if (Member.MemorizedSpells[slot].Pending)
            {
                Member.MemorizedSpells[slot] = default;
            }
        }
    }

    int IGoldBoxEffectSubject.RangerLevel => Member.Level(CharacterClass.Ranger);

    byte IGoldBoxEffectSubject.Constitution => Member.Score(Ability.Constitution);

    int IGoldBoxEffectSubject.FrontArmorClass
    {
        get => ArmorClassOffset - Member.Combat.ArmorClass;
        set => Member.Combat.ArmorClass = unchecked((byte)(ArmorClassOffset - value));
    }

    int IGoldBoxEffectSubject.RearArmorClass
    {
        get => ArmorClassOffset - Member.Combat.RearArmorClass;
        set => Member.Combat.RearArmorClass = unchecked((byte)(ArmorClassOffset - value));
    }

    byte IGoldBoxEffectSubject.BaseThac0 => Member.ToHit;

    byte IGoldBoxEffectSubject.AdjustedThac0
    {
        get => Member.Combat.ToHit;
        set => Member.Combat.ToHit = value;
    }

    int IGoldBoxEffectSubject.StrengthToHitAdjustment =>
        Member.UsesStrength ? StrengthRules.ToHitAdjustment(Strength) : 0;

    int IGoldBoxEffectSubject.StrengthDamageAdjustment =>
        Member.UsesStrength ? StrengthRules.DamageAdjustment(Strength) : 0;

    private byte Strength => StrengthRules.Translated(Member.Score(Ability.Strength), Member.ExceptionalStrength);
}
