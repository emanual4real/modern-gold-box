using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
// Developer tool: not present in the Pascal source. It is a port-only testing
// aid, gated like the source's developer password (ParamStr(2) = cmpStr,
// modeinit.pas:10).

using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Developer;

/// <summary>A parsed developer command. <c>Who</c> selects party members:
/// a 1-based party position, <c>all</c>, or a name or unique name prefix.</summary>
public abstract record DeveloperCommand;

public sealed record DeveloperHelpCommand : DeveloperCommand;

public sealed record DeveloperListPartyCommand : DeveloperCommand;

public sealed record DeveloperShowCommand(string Who) : DeveloperCommand;

public sealed record DeveloperGiveItemCommand(
    string Who,
    ItemTypeId Type,
    sbyte Plus = 0,
    byte? Quantity = null,
    byte Charges = 0,
    byte Effect = 0,
    byte Special = 0,
    bool Cursed = false) : DeveloperCommand;

/// <summary>Removes the item at a 1-based inventory position.</summary>
public sealed record DeveloperTakeItemCommand(
    string Who,
    int Position) : DeveloperCommand;

public sealed record DeveloperLearnSpellCommand(
    string Who,
    string Spell,
    bool Known = true) : DeveloperCommand;

public sealed record DeveloperMemorizeSpellCommand(
    string Who,
    string Spell) : DeveloperCommand;

public sealed record DeveloperForgetSpellCommand(
    string Who,
    string Spell) : DeveloperCommand;

public sealed record DeveloperSetAbilityCommand(
    string Who,
    Ability Ability,
    byte Value,
    byte? ExceptionalStrength = null) : DeveloperCommand;

public enum DeveloperHitPointField
{
    Current,
    Maximum,
}

public sealed record DeveloperSetHitPointsCommand(
    string Who,
    DeveloperHitPointField Field,
    byte Value) : DeveloperCommand;

public sealed record DeveloperSetExperienceCommand(
    string Who,
    int Value) : DeveloperCommand;

/// <summary>Sets a class level; the class index is the CharacterClass value
/// 0 (cleric) through 7 (knight), the ClassLevels order.</summary>
public sealed record DeveloperSetLevelCommand(
    string Who,
    int ClassIndex,
    sbyte Level) : DeveloperCommand;

public sealed record DeveloperSetMoneyCommand(
    string Who,
    CoinType Coin,
    long Value) : DeveloperCommand;

public sealed record DeveloperSetStatusCommand(
    string Who,
    CreatureStatus Status) : DeveloperCommand;

public sealed record DeveloperHealCommand(string Who) : DeveloperCommand;

/// <summary>Adds an effect node. <c>Effect</c> is an id, an affliction alias
/// (blind, disease, curse, poison, held) or an effect name or unique prefix.
/// A null <c>OnRemove</c> takes the alias's source value, otherwise false.</summary>
public sealed record DeveloperAddEffectCommand(
    string Who,
    string Effect,
    ushort Duration = 0,
    byte Strength = 255,
    bool? OnRemove = null) : DeveloperCommand;

/// <summary>Removes the first node with the effect id, or every node when
/// <c>All</c> is set, running each node's on-remove handler.</summary>
public sealed record DeveloperRemoveEffectCommand(
    string Who,
    string Effect,
    bool All = false) : DeveloperCommand;
