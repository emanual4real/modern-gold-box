using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat.Effects;

namespace Krynn.Core.Combat.Effects;

/// <summary>What the Krynn games' rules read of a creature beyond what the shared effect handlers do.</summary>
public interface IKrynnEffectSubject : IGoldBoxEffectSubject
{
    Race Race { get; }

    int ClassLevel(CharacterClass characterClass);

    // EffGhoulPara (CoK effhndlr.pas:1880-1885, DKK 1572-1576): an elf is a race up to Qualinesti elf, so not a half-elf.
    bool IGoldBoxEffectSubject.IsElf => Race <= Race.QualinestiElf;

    bool IGoldBoxEffectSubject.IsMonster => Race >= Race.Monster;

    int IGoldBoxEffectSubject.RangerLevel => ClassLevel(CharacterClass.Ranger);
}
