using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using DeathKnightsOfKrynn.Core.Combat;
using System.Buffers.Binary;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Import;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Import;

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
/// With a base item table, the load ends as saveload.pas (DKK), lines 551-553,
/// does: RecalcStats (charhlp.pas:693-784), then RecalcClassStats
/// (classcal.pas:145-191). Without one the derived values are CoK's.
///
/// RecalcAbility for Strength (saveload.pas line 552) runs on the effect
/// engine, out of a fight.
///
/// The party limits of chargen.pas (DKK) add character are applied by
/// <see cref="PartyFileLoader"/> (PartyLimits).
/// </remarks>
public sealed class ChampionsCharacterImporter
{
    // saveload.pas (DKK), lines 766-770: the two bytes at $267 of a CoK save,
    // which follow its one-byte disk number, so zone 0 bytes $266-$267.
    private const int VaultFundsOffset = 0x266;
    private const int NonPlayer = 0x80;
    // includes/c_npc.pas (DKK): a party member the computer runs for a while.
    private const int AnimatedPlayer = 0xB3;
    // DKK's highest effect number; the shared list numbers CoK-only effects above it
    // (docs/dev/krynn/dkk/unified-ids.md).
    private const int HighestEffect = 120;

    private readonly KrynnCharacterSaveMapper championsMapper = new();
    private readonly BaseItemTable? itemTable;

    /// <param name="itemTable">GDVars.baseItems: when given, an imported character's derived values are worked out again.</param>
    public ChampionsCharacterImporter(BaseItemTable? itemTable = null) => this.itemTable = itemTable;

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
            ? ConvertSpells(source, changes)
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
                new sbyte[8],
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
            keptItems.Select(item => ConvertItem(item, changes)).ToArray(),
            // PORT DEFECT: saveload.pas (DKK), lines 523-546 copies each effect id
            // unchanged, so an id the two games number differently changes
            // meaning (CoK's Curse effect 2 becomes DKK's stun on hit). User
            // decision, 2026-12-22: translate through the shared list
            // (docs/dev/krynn/dkk/unified-ids.md). An effect DKK does not have is
            // dropped and reported.
            ConvertEffects(source, changes));
        if (itemTable is not null)
        {
            // saveload.pas (DKK), lines 551-553: RecalcStats, RecalcAbility(Strength), then RecalcClassStats.
            CharacterStats.Recalculate(character, itemTable, 0);
            character = RecalcStrength(character, itemTable);
            ClassCalculator.RecalcClassStats(character, itemTable);
        }

        return new(character, changes);
    }

    /// <summary>saveload.pas (DKK) line 552: FxEngine.RecalcAbility(character, Strength), run on the effect engine out of a fight.</summary>
    private static DeathKnightsCharacter RecalcStrength(DeathKnightsCharacter character, BaseItemTable table)
    {
        var creature = new RoundCreature(character);
        var arena = new CombatArena(new byte[CombatArena.Width * CombatArena.Height]);
        var state = new CombatState(arena, [], [], [], []) { InCombat = false };
        var engine = new DeathKnightsOfKrynn.Formats.Scripting.FightAiServices([creature], state, table, 0, 0, 0, new SystemRandom()).Effects;
        engine.RecalcAbility(creature, 0);
        return creature.Character;
    }

    // saveload.pas (DKK), lines 466-470: 58 memorized slots, 107 known spells
    // and five slot levels for each of the four spell classes.
    // PORT DEFECT: the source copies each spell id unchanged (see the effects
    // above). Translated through the shared list, 2026-12-22; a spell DKK does
    // not have is dropped and reported.
    // The 114 flags of the spell book: spell n at index n - 1.
    private static byte[] KnownFlags(IEnumerable<byte> spells)
    {
        var flags = new byte[SpellBlock.SpellCount];
        foreach (var number in spells.Where(number => number is >= 1 and <= SpellBlock.SpellCount))
        {
            flags[number - 1] = 1;
        }
        return flags;
    }

    private static SpellBlock ConvertSpells(KrynnCharacterSave source, List<string> changes) =>
        new(
            source.Spells.Memorized
                .Select(m => (m.Slot, Spell: DkkSpell(m.Spell, changes), m.Pending))
                .Where(m => m.Spell != 0)
                .Select(m => new MemorizedSpell(m.Slot, m.Spell, m.Pending))
                .ToArray(),
            KnownFlags(source.Spells.Known.Select(name => DkkSpell(name, changes))),
            source.SpellSlots
                .Select(levels => (IReadOnlyList<byte>)levels
                    .Concat(new byte[SpellBlock.SpellLevelCount - levels.Count])
                    .ToArray())
                .ToArray());

    private static Effect[] ConvertEffects(KrynnCharacterSave source, List<string> changes) =>
        source.Effects
            .Select(e => (Number: DkkEffect(e.Id, changes), Effect: e))
            .Where(e => e.Number != 0)
            .Select(e => new Effect(e.Number, e.Effect.Duration, e.Effect.Strength, e.Effect.OnRemove))
            .ToArray();

    /// <summary>
    /// DKK's number for a spell saved by name: the shared list uses DKK's
    /// numbers, so it is the kind's own number when DKK has the spell and 0
    /// when only CoK does.
    /// </summary>
    private static byte DkkSpell(string name, List<string> changes)
    {
        var spell = KrynnMagicNames.Spell(name);
        if ((int)spell.Kind is >= 1 and <= SpellBlock.SpellCount)
        {
            return (byte)spell.Kind;
        }

        if (spell.Kind != SpellKind.None)
        {
            var label = ChampionsOfKrynn.Core.Magic.KnownSpellNames.Get(spell) ?? name;
            var note = $"Spell dropped: {label} is not in the new game.";
            if (!changes.Contains(note))
            {
                changes.Add(note);
            }
        }

        return 0;
    }

    private static byte DkkEffect(string name, List<string> changes)
    {
        var effect = KrynnMagicNames.Effect(name);
        if ((int)effect.Kind is >= 1 and <= HighestEffect)
        {
            return (byte)effect.Kind;
        }

        if (effect.Kind != EffectKind.None)
        {
            var label = ChampionsOfKrynn.Core.Magic.KnownEffectNames.Get(effect) ?? name;
            var note = $"Effect dropped: {label} is not in the new game.";
            if (!changes.Contains(note))
            {
                changes.Add(note);
            }
        }

        return 0;
    }

    // A standard item's effect byte is a number whose list depends on the special byte, so it is translated as the game reads it
    // (user decision, 2026-12-22, as for spells and effects): below $80 a spell the item casts (bit 7 kept; viewchar.pas, DKK, 776-778);
    // $80 and up with kind 0 or 2 the effect readying it grants (viewchar.pas, DKK, 590-597). Other kinds hold an ability, a
    // strength or an alignment (fxengine.pas, DKK, 860-916; combatai.pas, DKK, 597) and are copied.
    // DECIDED (user, 2026-12-22): the source copies the byte unchanged (saveload.pas, DKK, lines 523-546), so a CoK ring of fire resistance
    // (effect 61) would make its wearer feebleminded.
    private static (byte Effect, byte Special) ConvertItemPower(KrynnItemSave item, List<string> changes)
    {
        var effect = item.Variant.Standard?.Effect ?? 0;
        var special = item.Variant.Standard?.Special ?? 0;
        if (effect == 0)
        {
            return (effect, special);
        }

        int converted;
        if (special < 0x80)
        {
            var kind = (int)ChampionsOfKrynn.Core.Magic.ChampionsMagicIds.ToSpellKind((byte)(effect & 0x7F));
            converted = kind is >= 1 and <= SpellBlock.SpellCount ? kind | (effect & 0x80) : 0;
        }
        else if (ItemToggleRules.ActionFor(special, equipping: true) == ItemToggleAction.ItemEffect)
        {
            var kind = (int)ChampionsOfKrynn.Core.Magic.ChampionsMagicIds.ToEffectKind(effect);
            converted = kind is >= 1 and <= HighestEffect ? kind : 0;
        }
        else
        {
            return (effect, special);
        }

        if (converted != 0)
        {
            return ((byte)converted, special);
        }

        changes.Add($"{item.Name} loses its power, which is not in the new game.");
        return (0, 0);
    }

    private static Item ConvertItem(KrynnItemSave item, List<string> changes)
    {
        var (effect, special) = ConvertItemPower(item, changes);
        return new(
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
            effect,
            special,
            item.Variant.Scroll?
                .Select(s => DkkSpell(s.Spell, changes) is var spell and not 0
                    ? new ScrollSpell(spell, s.Pending)
                    : new ScrollSpell(0, false))
                .ToArray());
    }
}
