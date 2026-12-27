using Krynn.Core.Characters;
using Krynn.Core.Deities;
using Krynn.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>The frame a Memorize or Scribe list is shown in; the host's text grid draws it.</summary>
public enum SpellListFrame
{
    /// <summary>No list has been shown: the camp screen is still up.</summary>
    None,

    /// <summary>border.pas:DrawTitleInset.</summary>
    TitleInset,

    /// <summary>border.pas:DrawMemorizeFrame.</summary>
    Memorize,
}

// The camp session as the host of the shared Memorize and Scribe screen.
public sealed partial class CampScreenSession
{
    private PreparationHost? preparation;

    /// <summary>The current member's spells, for the <see cref="SpellPreparationScreen"/> shown while <see cref="Mode"/> is Memorize or Scribe.</summary>
    public ISpellPreparationHost SpellPreparation => preparation ??= new PreparationHost(this);

    public SpellListFrame ListFrame { get; private set; }

    private void BeginPreparation(CampScreenMode preparing)
    {
        if (Session.Party.Current is null)
        {
            Status = "The party has no current character.";
            return;
        }
        ListFrame = SpellListFrame.None;
        Mode = preparing;
        Status = string.Empty;
    }

    /// <summary>The Memorize or Scribe screen is over: back to the Magic menu.</summary>
    public void LeaveSpellPreparation()
    {
        if (Mode is not (CampScreenMode.Memorize or CampScreenMode.Scribe))
        {
            return;
        }
        Selection = Mode == CampScreenMode.Scribe ? 2 : 1;
        Mode = CampScreenMode.Magic;
        ListFrame = SpellListFrame.None;
        RestartPictureTimer();
    }

    // camp.pas:DisplaySpellSlots (CoK 316-405): a line for each kind of spell the character has slots for, and the moon's bonus.
    private List<string> SlotLines(Character character)
    {
        var calculator = new SpellSlotCalculator(KnownSpellDefinitions.All);
        string[] labels = ["    Cleric Spells:", "     Druid Spells:", "   Special Spells:", "Magic-User Spells:"];
        var result = new List<string>();
        var bonus = MageBonusSpells(character);
        for (byte spellClass = 0; spellClass < 4; spellClass++)
        {
            var values = new List<string>();
            var visible = false;
            if (spellClass == 2)
            {
                if (character.Progression.ClassLevels[(int)CharacterClass.Cleric] <= 0)
                {
                    continue;
                }
                visible = DeityRules.GrantsClericSpells(character.Identity.Deity);
                values.Add(calculator.Calculate(character, 0, spellClass).Remaining.ToString());
                values.AddRange(Enumerable.Repeat(" ", 4));
            }
            else
            {
                for (byte level = 1; level <= 5; level++)
                {
                    if (character.SpellSlots.Get(spellClass, level) > 0)
                    {
                        visible = true;
                        values.Add(calculator.Calculate(character, level, spellClass).Remaining.ToString());
                    }
                    else
                    {
                        values.Add(" ");
                    }
                }
            }
            if (visible)
            {
                result.Add($"{labels[spellClass]} " + string.Join("  ", values));
            }
        }
        if (bonus > 0)
        {
            // DECIDED: user override. The label has a colon, which the source does not (camp.pas:400). The count stays in the class
            // lines' first column (camp.pas:387-401).
            result.Add($"     Bonus Spells: {bonus}");
        }
        return result;
    }

    private bool HasMemorizeSlots(Character character)
    {
        for (var spellClass = 0; spellClass < 4; spellClass++)
        {
            for (var spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                if (character.SpellSlots.Get((byte)spellClass, (byte)spellLevel) > 0)
                {
                    return true;
                }
            }
        }
        return MageBonusSpells(character) > 0 ||
            character.Progression.ClassLevels[(int)CharacterClass.Cleric] > 0 && DeityRules.GrantsClericSpells(character.Identity.Deity);
    }

    // camp.pas:DisplaySpellSlots, lines 358-376: GDVars.bonusSpells for the current character, recomputed before each Memorize choice
    // (camp.pas:479) as the source does.
    private byte MageBonusSpells(Character character)
    {
        if (character.Progression.ClassLevels[(int)CharacterClass.Mage] <= 0 || character.Identity.RobeOrder == 0)
        {
            return 0;
        }
        // The source always has zone 0 (gameinit.pas:118-124 fills it for a new game), so a camp with no world yet reads a new game's
        // words rather than having no bonus.
        var bonus = Session.GetOrCreateKrynnWorld().MageRobeBonusSpells(character.Identity.RobeOrder);
        var calculator = new SpellSlotCalculator(KnownSpellDefinitions.All);
        var remaining = CampSpellRules.RemainingBonusSpells(
            bonus,
            5,
            level => (character.SpellSlots.Get(3, (byte)level), calculator.Calculate(character, (byte)level, 3).Used));
        return checked((byte)remaining);
    }

    private sealed class PreparationHost(CampScreenSession owner) : ISpellPreparationHost
    {
        private const byte LightGreen = 10;
        private SpellMenuEntry[] entries = [];

        private Character Current => owner.Session.Party.Current!;

        public IPartyMember Member => new PartyMemberView(Current);

        public byte TextDelay => owner.Session.Options.GameDelay;

        public string? MemorizeRefusal() =>
            SpellActivityPolicy.Check(Current, SpellActivity.Memorize, owner.AntiMagicArea).FailureReason;

        public string? ScribeRefusal() =>
            SpellActivityPolicy.Check(Current, SpellActivity.Scribe, owner.AntiMagicArea).FailureReason;

        public IReadOnlyList<VerticalMenuRow>? List(SpellPreparationList list)
        {
            var mode = list switch
            {
                SpellPreparationList.PendingMemorized => SpellMenuMode.PendingMemorization,
                SpellPreparationList.Known => SpellMenuMode.KnownNotMemorized,
                SpellPreparationList.PendingScribed => SpellMenuMode.PendingScribing,
                _ => SpellMenuMode.AllScrolls,
            };
            var rows = new SpellMenuListBuilder().Build(Current, mode, false).Rows ?? [];
            entries = [.. rows.Where(row => !row.IsHeader).Select(row => row.Entry!)];
            return entries.Length == 0
                ? null
                : [.. rows.Select(SpellMenuMembers.From).Select(member => new VerticalMenuRow(member.Text, member.IsLabel))];
        }

        public bool DrawSlots(IndexedCanvas canvas, CanvasText text)
        {
            if (!owner.HasMemorizeSlots(Current))
            {
                return false;
            }
            CanvasText.ClearRect(canvas, 1, 18, 38, 22);
            var row = 18;
            foreach (var line in owner.SlotLines(Current))
            {
                text.DisplayString(canvas, 1, row++, LightGreen, 0, line.Length > 38 ? line[..38] : line);
            }
            return true;
        }

        public void DrawListFrame(IndexedCanvas canvas, bool memorize)
        {
            // border.pas:DrawMemorizeFrame clears only rows 1 to 16: the slot table below the divider is already drawn.
            CanvasText.ClearRect(canvas, 1, 1, 38, memorize ? 16 : 22);
            owner.ListFrame = memorize ? SpellListFrame.Memorize : SpellListFrame.TitleInset;
        }

        public bool? Memorize(int entry)
        {
            var spell = entries[entry].Spell;
            var castClass = SpellDefinition(spell).CastClass;
            var result = owner.memorize.Execute(Current, spell, castClass == 3 && owner.MageBonusSpells(Current) > 0);
            return result.Succeeded ? castClass == 2 : null;
        }

        public string? Scribe(int entry)
        {
            var chosen = entries[entry];
            var result = owner.scribe.Execute(Current, chosen.Spell, chosen.SourceItem, chosen.SourceSlot);
            return result.Succeeded ? null : result.FailureReason;
        }

        public void ResetMemorize() => CampSpellActivities.ResetMemorize(Current);

        public void ResetScribe() => CampSpellActivities.ResetScribe(Current);
    }
}
