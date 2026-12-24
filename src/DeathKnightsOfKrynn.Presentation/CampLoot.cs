using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>postcbt.pas:PostCombatSummary (237-290) and LootMenu (402-484): what a won fight shows, then the treasure menu.</summary>
public sealed partial class CampMenu
{
    public const string LootWords = "View Take Pool Share Detect Exit";
    public const string MsgPartyFled = "the party has fled.";
    public const string MsgLostFight = "you have lost the fight.";
    public const string MsgWonDuel = "you have won the duel.";
    public const string MsgPartyWon = "the party has won.";
    public const string MsgPartyTreasure = "the party has found treasure";
    public const string MsgNoTreasure = "the party has found no treasure";
    public const string DuelistReceives = "the duelist receives ";
    public const string EachReceives = "each character receives ";
    public const string ExperiencePoints = "experience points.";
    public const string TreasureLeft1 = "there is still treasure left. ";
    public const string TreasureLeft2 = "do you want to go back and claim your treasure?";

    // gdconsts.pas:C_Spell.DETECT_MAGIC_CLERIC, _MAGE, _DRUID and _GIFT: the spell ids named Detect Magic.
    public static readonly byte[] DetectMagicSpellIds = [5, 11, 77, 103];
    private static byte[] DetectMagicSpells => DetectMagicSpellIds;

    /// <summary>postcbt.pas:PostCombat (545-560): the summary, then the treasure menu when anything was found.</summary>
    public void BeginLoot(IndexedCanvas canvas, PostCombatEvent settled)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        town = TownKind.Loot;
        townReturn = state.Interface;
        state.Interface = InterfaceState.Loot;
        verticalClick.Interface = state.Interface;
        state.TreasureItems.Clear();
        foreach (var item in settled.Treasure ?? [])
        {
            state.TreasureItems.Add(item);
        }
        townChoice = 1;
        IsOpen = true;
        flowEnd = c =>
        {
            var (coins, items) = Treasure();
            if (coins || items)
            {
                // LootMenu starts with CharHlp.DisplayNoncombatInterface.
                RedrawRequested = true;
                afterRedraw = ReopenTown;
                mode = Mode.Pause;
            }
            else
            {
                EndTown(c);
            }
        };
        StartFlow(canvas, SummaryFlow(canvas, settled));
    }

    private IEnumerable<bool> SummaryFlow(IndexedCanvas canvas, PostCombatEvent settled)
    {
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        var line = settled.Outcome switch
        {
            PostCombatOutcome.Fled => MsgPartyFled,
            PostCombatOutcome.Lost => MsgLostFight,
            PostCombatOutcome.WonDuel => MsgWonDuel,
            PostCombatOutcome.Won => MsgPartyWon,
            _ => MsgPartyTreasure,
        };
        text.DisplayString(canvas, 1, 3, LightGreen, 0, line);
        if (!settled.MirrorDuel)
        {
            text.DisplayString(canvas, 1, 5, LightGreen, 0, (settled.Duel ? DuelistReceives : EachReceives) + settled.ExperienceShare);
            text.DisplayString(canvas, 1, 7, LightGreen, 0, ExperiencePoints);
        }
        var (coins, items) = Treasure();
        text.DisplayString(canvas, 1, 10, LightGreen, 0, coins || items ? MsgPartyTreasure : MsgNoTreasure);
        // eclmenu.pas:762-785: the words of the menu text, one choice; Enter answers it.
        var (words, _, shortcuts) = ScriptMenuText.MenuToOptions(ScriptMenuText.PressToContinue);
        menu.Menu.EnableChoices((byte)Math.Max(0, shortcuts - 1));
        menu.Menu.SelectedChoice = 1;
        mode = Mode.Choice;
        menu.Open(canvas, "", words, allowExitKeys: true);
        yield return true;
    }

    private byte? DetectSpell() =>
        state.Current is { Enabled: true, Spells: { } block } && block.Memorized.FirstOrDefault(spell => DetectMagicSpells.Contains(spell.Spell)) is { Spell: > 0 } found
            ? found.Spell
            : null;

    // postcbt.pas:421-446: Take with treasure, Share with money, Detect with a Detect Magic memorized and items to look at.
    private void ReopenLoot(IndexedCanvas canvas, bool coins, bool items, HorizontalMenu table, ref byte count)
    {
        for (byte i = 0; i <= 5; i++)
        {
            var offered = i switch
            {
                1 => coins || items,
                3 => coins,
                4 => items && DetectSpell() is not null,
                _ => true,
            };
            if (offered)
            {
                table.AppendChoice(i, ref count);
            }
        }
        table.SelectedChoice = townChoice;
        menu.Open(canvas, "", LootWords);
    }

    private void LootAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            if (answer == Escape)
            {
                answer = 5;
            }
            else
            {
                if (answer is Up or Down)
                {
                    SelectAdjacent(canvas, answer);
                }
                ReopenTown(canvas);
                return;
            }
        }
        switch (answer)
        {
            case 0:
                StartView(canvas);
                return;
            case 1:
                flowEnd = AfterMoneyRedraw;
                StartFlow(canvas, LootTakeFlow(canvas));
                return;
            case 2:
                PoolParty();
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            case 3:
                SharePool();
                RedisplayParty(canvas);
                ReopenTown(canvas);
                return;
            case 4:
                if (DetectSpell() is { } spell)
                {
                    flowEnd = ReopenTown;
                    castingFromItem = false;
                    StartFlow(canvas, CastOne(canvas, spell));
                    return;
                }
                ReopenTown(canvas);
                return;
            default:
                flowEnd = ReopenTown;
                StartFlow(canvas, LeaveTownFlow(canvas));
                return;
        }
    }
}
