using System.Buffers.Binary;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Formats.Import;

/// <summary>An imported character and what the import changed or dropped.</summary>
public sealed record ImportedCharacter(
    DeathKnightsCharacter Character,
    IReadOnlyList<string> Changes);

/// <summary>
/// The members and vault funds taken from a CoK slot save, and the names of
/// the NPCs that were left behind.
/// </summary>
public sealed record ImportedParty(
    IReadOnlyList<ImportedCharacter> Members,
    IReadOnlyList<string> LeftBehind,
    ushort VaultFunds);

/// <summary>
/// Converts Champions of Krynn's JSON characters to Death Knights of Krynn
/// characters as saveload.pas (DKK), lines 405-553, converts the original
/// records. The inputs are not changed.
/// </summary>
/// <remarks>
/// PORT DEFECT: DKK reads CoK's original character and save files
/// (saveload.pas, DKK, lines 440-460 and 763-771); the port reads CoK's JSON
/// files only (user decision, 2026-12-21).
///
/// Unimplemented: after loading, saveload.pas (DKK), lines 551-553, calls
/// RecalcStats (charhlp.pas:693-784), RecalcAbility for Strength
/// (fxengine.pas) and RecalcClassStats (classcal.pas:145-191). Until those
/// are ported, the derived values are CoK's.
///
/// Unimplemented: the party limits of chargen.pas (DKK), add character
/// (six player characters, eight members, three rangers, no duplicate).
/// </remarks>
public sealed class ChampionsCharacterImporter
{
    // saveload.pas (DKK), lines 766-770: the two bytes at $267 of a CoK save,
    // which follow its one-byte disk number, so zone 0 bytes $266-$267.
    private const int VaultFundsOffset = 0x266;
    private const int NonPlayer = 0x80;
    // includes/c_npc.pas (DKK): a party member the computer runs for a while.
    private const int AnimatedPlayer = 0xB3;

    private readonly KrynnCharacterSaveMapper championsMapper = new();

    /// <summary>Imports one CoK roster character.</summary>
    /// <exception cref="InvalidDataException">
    /// The save is not valid, or it is an NPC, which DKK does not offer to add.
    /// </exception>
    public ImportedCharacter ImportCharacter(KrynnCharacterSave source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // saveload.pas (DKK), line 163 onwards (LoadCharlist): a file whose
        // npc byte is above $7F is left out of the list.
        if (IsNonPlayer(source))
        {
            throw new InvalidDataException("A non-player character cannot be added.");
        }

        return Convert(source);
    }

    /// <summary>Imports the party and vault funds of a CoK slot save.</summary>
    /// <remarks>
    /// SOURCE DEFECT: saveload.pas (DKK), lines 785-801, means to leave out
    /// NPCs, but lines 446-455 never copy the npc byte (CoK $E7), so it is
    /// always 0 there. Fixed (user decision, 2026-12-21).
    ///
    /// PORT DEFECT: CoK's NPCs are left behind, where DKK takes them in as
    /// player characters. A player character the computer was running
    /// (npc $B3) is kept; the source's test at line 785 would not keep it.
    /// </remarks>
    public ImportedParty ImportParty(KrynnSaveFile source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Party?.Members is not { } members ||
            source.World?.Zone0 is not { Length: >= VaultFundsOffset + 2 } zone0 ||
            members.Any(member => member?.Character?.Identity is null))
        {
            throw new InvalidDataException("The save is missing its party or world.");
        }

        var characters = members.Select(member => member.Character).ToArray();
        return new(
            characters.Where(c => !IsNonPlayer(c)).Select(Convert).ToArray(),
            characters.Where(IsNonPlayer).Select(c => c.Identity.Name).ToArray(),
            BinaryPrimitives.ReadUInt16LittleEndian(zone0.AsSpan(VaultFundsOffset)));
    }

    private static bool IsNonPlayer(KrynnCharacterSave source) =>
        source.Identity?.Npc is >= NonPlayer and not AnimatedPlayer;

    private ImportedCharacter Convert(KrynnCharacterSave source)
    {
        // Refuse anything CoK itself could not load.
        championsMapper.ToDomain(source, new(1), index => new(index + 1));

        var identity = source.Identity;
        var progression = source.Progression;
        var runtime = source.Runtime;
        var race = Enum.Parse<Race>(identity.Race);
        var characterClass = Enum.Parse<CharacterClass>(identity.CharacterClass);
        var age = ChampionsImportRules.ImportedAge(race, identity.Age);
        var changes = new List<string>();

        if (age != identity.Age)
        {
            changes.Add($"Age changed from {identity.Age} to {age}.");
        }

        var keptItems = source.Items
            .Where(item => ChampionsImportRules.KeepsItem(item.Type))
            .ToArray();
        changes.AddRange(source.Items
            .Where(item => !ChampionsImportRules.KeepsItem(item.Type))
            .Select(item => $"Item dropped: {item.Name}."));

        var spells = ChampionsImportRules.KeepsSpells(characterClass)
            ? ConvertSpells(source)
            : null;
        if (spells is null &&
            (source.Spells.Memorized.Count > 0 || source.Spells.Known.Count > 0))
        {
            changes.Add("Spells dropped: this class takes none into the new game.");
        }

        var money = source.Money;
        if (money.Silver != 0 || money.Copper != 0 || money.Bronze != 0 || money.Platinum != 0)
        {
            changes.Add("Silver, copper, bronze and platinum coins dropped.");
        }

        if (progression.DrainedLevels != 0)
        {
            changes.Add("The record of drained levels is dropped.");
        }

        var character = new DeathKnightsCharacter(
            new(
                identity.Name,
                race,
                characterClass,
                identity.Gender,
                identity.Alignment,
                identity.KnightOrder,
                identity.Deity,
                identity.RobeOrder,
                // saveload.pas (DKK), line 447: CoK's levelBucket lands here.
                CureAbility: progression.LevelBucket,
                age,
                Npc: 0,
                identity.CreatureId,
                TypeFlags: identity.CharacterType,
                ImmunityFlags: runtime.TargetFlags),
            Enum.Parse<CreatureStatus>(source.Status),
            source.InPlay,
            source.Abilities.Select(a => new AbilityScore(a.Base, a.Current)).ToArray(),
            progression.ExceptionalStrength,
            progression.BaseExceptionalStrength,
            new(
                source.CurrentHitPoints,
                source.MaximumHitPoints,
                // saveload.pas (DKK), lines 451-452: CoK $11B and $132.
                BaseMaximum: progression.RolledHitPoints,
                OldMaximum: 0,
                Rolled: progression.ExperienceBonusPerHitPoint),
            new(
                progression.ClassLevels.ToArray(),
                progression.EarlierClassLevels.ToArray(),
                progression.HighestLevel,
                progression.Experience,
                OldExperience: 0,
                progression.ExperienceAward,
                LevelUpReady: 0),
            new((ushort)money.Steel, (ushort)money.Gems, (ushort)money.Jewelry),
            source.Spells.SpellPreparation,
            spells,
            new(
                progression.BaseThac0,
                runtime.AdjustedThac0,
                progression.BaseArmorClass,
                runtime.FrontArmorClass,
                runtime.RearArmorClass,
                progression.MovementBase,
                runtime.CurrentMovement,
                runtime.Attacks,
                runtime.SecondaryAttacks,
                runtime.Unarmed
                    .Select(p => new AttackProfile(0, p.Rolls, p.Dice, p.Modifier))
                    .ToArray(),
                runtime.Current
                    .Select(p => new AttackProfile(p.Attacks, p.Rolls, p.Dice, p.Modifier))
                    .ToArray(),
                source.SavingThrows.Values.ToArray(),
                source.SavingThrows.Bonus,
                runtime.ThiefSkills.ToArray(),
                runtime.LevelUndead,
                runtime.ClassMask,
                runtime.HandsEquipped,
                progression.UsesStrength,
                SpellResistance: runtime.MagicResistance,
                Side: runtime.Hostile,
                runtime.QuickFight),
            new(
                source.Appearance.IconDimensions,
                source.Appearance.IconHead,
                source.Appearance.IconBody,
                source.Appearance.IconSize,
                source.Appearance.PartyOrder,
                source.Appearance.IconColors.ToArray()),
            runtime.Encumbrance,
            runtime.ItemCount,
            keptItems.Select(ConvertItem).ToArray(),
            // saveload.pas (DKK), lines 523-546: effects are copied unchanged.
            // SOURCE DEFECT: the two games number many effects differently, so
            // some ids change meaning. The same holds for item effect bytes and
            // some spell ids. Preserved.
            source.Effects
                .Select(e => new Effect(e.Id, e.Duration, e.Strength, e.OnRemove))
                .ToArray());
        return new(character, changes);
    }

    // saveload.pas (DKK), lines 466-470: 58 memorized slots, 107 known spells
    // and five slot levels for each of the four spell classes.
    private static SpellBlock ConvertSpells(KrynnCharacterSave source) =>
        new(
            source.Spells.Memorized
                .Select(m => new MemorizedSpell(m.Slot, m.Spell, m.Pending))
                .ToArray(),
            source.Spells.Known.ToArray(),
            source.SpellSlots
                .Select(levels => (IReadOnlyList<byte>)levels
                    .Concat(new byte[SpellBlock.SpellLevelCount - levels.Count])
                    .ToArray())
                .ToArray());

    private static Item ConvertItem(KrynnItemSave item) =>
        new(
            item.Name,
            item.Type,
            [item.FirstNameId, item.SecondNameId, item.ThirdNameId],
            item.Plus,
            item.SaveBonus,
            item.Equipped,
            item.UnidentifiedMask,
            item.Cursed,
            item.Weight,
            item.Quantity,
            item.Value,
            item.Variant.Standard?.Charges ?? 0,
            item.Variant.Standard?.Effect ?? 0,
            item.Variant.Standard?.Special ?? 0,
            item.Variant.Scroll?
                .Select(s => new ScrollSpell(s.Spell, s.Pending))
                .ToArray());
}
