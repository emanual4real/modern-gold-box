using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Combat;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGamePostCombat
{
    private PostCombatScreenSession? session;
    private bool withoutFight;
    private readonly InputEdgeTracker<Keys> input = new();

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Resolution.Outcome ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort SourceCombatResult =>
        session?.SourceCombatResult ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public ushort MonstersDefeated =>
        session?.MonstersDefeated ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public bool BankFlagRaised =>
        session?.BankFlagRaised ??
        throw new InvalidOperationException(
            "Post-combat has not resolved.");

    public void Start(
        Party party,
        CombatEncounterResult combat,
        IReadOnlyList<CombatantState> combatants,
        KeyboardState keyboard,
        bool reviveZone,
        bool duel,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null)
    {
        withoutFight = false;
        session = new(
            party,
            combat,
            combatants,
            duel: duel,
            reviveZone: reviveZone,
            suppressLootItems: suppressLootItems,
            itemCatalog: itemCatalog,
            withholdExperience: withholdExperience,
            pendingTreasure: pendingTreasure);
        input.Reset(keyboard.GetPressedKeys());
    }

    /// <summary>
    /// Runs the post-combat treasure and summary for a COMBAT with no
    /// monsters, as eclvm.pas:EclCombat does at lines 954-966: no fight is
    /// shown and the party alone is settled.
    /// </summary>
    public void StartWithoutFight(
        Party party,
        KeyboardState keyboard,
        bool reviveZone,
        bool suppressLootItems = false,
        BaseItemCatalog? itemCatalog = null,
        bool withholdExperience = false,
        PostCombatLoot? pendingTreasure = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        var combatants = party.Members
            .Select((member, index) => new CombatantState(
                member,
                CombatSide.Player,
                new(1, 1 + index),
                isPartyMember: true))
            .ToArray();
        var result = new CombatEncounterResult(
            new CombatEndResult(
                CombatOutcome.PlayerVictory,
                0,
                combatants.Length,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);
        Start(
            party,
            result,
            combatants,
            keyboard,
            reviveZone,
            duel: false,
            suppressLootItems,
            itemCatalog,
            withholdExperience,
            pendingTreasure);
        withoutFight = true;
    }

    public void Reset()
    {
        session = null;
        withoutFight = false;
        input.Reset([]);
    }

    public void Update(KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (session is null)
        {
            return;
        }
        if (session.Mode == PostCombatScreenMode.LootMenu)
        {
            if (input.IsPressed(Keys.Left))
            {
                session.LootSession.MoveCoinSelection(-1);
            }
            if (input.IsPressed(Keys.Right))
            {
                session.LootSession.MoveCoinSelection(1);
            }
            if (input.IsPressed(Keys.Up))
            {
                session.LootSession.SelectPreviousPartyMember();
            }
            if (input.IsPressed(Keys.Down))
            {
                session.LootSession.SelectNextPartyMember();
            }
            if (input.IsPressed(Keys.PageUp))
            {
                session.LootSession.MoveItemSelection(-1);
            }
            if (input.IsPressed(Keys.PageDown))
            {
                session.LootSession.MoveItemSelection(1);
            }
            if (input.IsPressed(Keys.M))
            {
                session.BeginMoneyTake();
            }
            if (input.IsPressed(Keys.I))
            {
                session.LootSession.TakeSelectedItem();
            }
            if (input.IsPressed(Keys.P))
            {
                session.LootSession.PoolPartyMoney();
            }
            if (input.IsPressed(Keys.S))
            {
                session.LootSession.SharePartyMoney();
            }
            if (input.IsPressed(Keys.V))
            {
                session.BeginCharacterView();
            }
            if (input.IsPressed(Keys.D) &&
                session.LootSession.CanDetectMagic)
            {
                session.LootSession.DetectMagic();
            }
            if (input.IsPressed(Keys.Escape))
            {
                session.RequestExit();
            }
            if (input.IsPressed(Keys.Enter))
            {
                session.RequestExit();
            }
            return;
        }
        if (session.Mode ==
            PostCombatScreenMode.ViewCharacter)
        {
            if (input.IsPressed(Keys.Enter) ||
                input.IsPressed(Keys.Escape))
            {
                session.EndCharacterView();
            }
            return;
        }
        if (session.Mode == PostCombatScreenMode.TakeMoney)
        {
            if (TryPressedDigit(out var digit))
            {
                session.TypeMoneyDigit(digit);
            }
            if (input.IsPressed(Keys.Back))
            {
                session.BackspaceMoneyAmount();
            }
            if (input.IsPressed(Keys.Enter))
            {
                session.SubmitMoneyTake();
            }
            if (input.IsPressed(Keys.Escape))
            {
                session.CancelMoneyTake();
            }
            return;
        }
        if (session.Mode == PostCombatScreenMode.ConfirmAbandon)
        {
            if (input.IsPressed(Keys.Left) ||
                input.IsPressed(Keys.Up))
            {
                session.SelectAbandon(true);
            }
            if (input.IsPressed(Keys.Right) ||
                input.IsPressed(Keys.Down))
            {
                session.SelectAbandon(false);
            }
            if (input.IsPressed(Keys.Escape))
            {
                session.CancelAbandon();
            }
            if (input.IsPressed(Keys.Enter))
            {
                session.Activate();
            }
            return;
        }
        if (input.IsPressed(Keys.Enter))
        {
            session.Activate();
        }
    }

    public void Draw(MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        if (session.Mode ==
            PostCombatScreenMode.LootMenu)
        {
            DrawLootMenu(screen, session);
            return;
        }
        if (session.Mode ==
            PostCombatScreenMode.TakeMoney)
        {
            DrawMoneyInput(screen, session);
            return;
        }
        if (session.Mode ==
            PostCombatScreenMode.ViewCharacter)
        {
            DrawCharacterView(screen, session);
            return;
        }
        if (session.Mode ==
            PostCombatScreenMode.ConfirmAbandon)
        {
            DrawAbandonConfirmation(screen, session);
            return;
        }
        screen.Write(
            2,
            1,
            14,
            0,
            "POST COMBAT");
        if (withoutFight)
        {
            // postcbt.pas:PostCombatSummary, lines 311-315: with no
            // monsters fought, a bank withdrawal names the fee, otherwise
            // the party has found treasure.
            if (session.WithheldExperience)
            {
                screen.Write(2, 3, 10, 0, "THE PARTY MAKES A WITHDRAWL.  A SMALL");
                screen.Write(2, 4, 10, 0, "FEE HAS BEEN ASSESSED BY THE BANK.");
            }
            else
            {
                screen.Write(2, 3, 10, 0, "THE PARTY HAS FOUND TREASURE!");
            }
        }
        else
        {
        screen.Write(
            2,
            3,
            10,
            0,
            $"OUTCOME {session.Resolution.Outcome}");
        screen.Write(
            2,
            4,
            7,
            0,
            $"ROUNDS {session.Combat.Rounds.Count}  " +
            $"REMOVED {session.Resolution.RemovedMembers.Count}");
        }
        var row = 6;
        foreach (var line in session.MemberLines)
        {
            screen.Write(
                2,
                row++,
                7,
                0,
                Truncate(line, 36));
        }
        row++;
        foreach (var award in session.ExperienceAwards)
        {
            screen.Write(
                2,
                row++,
                10,
                0,
                $"ID {award.Key.Value} XP +{award.Value}");
        }
        foreach (var message in session.NpcShareMessages)
        {
            if (row >= 20)
            {
                break;
            }
            screen.Write(
                2,
                row++,
                14,
                0,
                Truncate(message, 36));
        }
        if (session.WithheldExperience)
        {
            screen.Write(
                2,
                21,
                10,
                0,
                "BANK WITHDRAWAL: XP WITHHELD");
        }
        screen.Write(
            2,
            22,
            10,
            0,
            session.Resolution.PartyDestroyed
                ? "THE PARTY HAS FALLEN."
                : session.Resolution.PartyFled
                    ? "THE PARTY ESCAPED."
                    : "THE PARTY SURVIVED.");
        screen.Write(
            2,
            24,
            8,
            0,
            "ENTER CONTINUE");
    }

    private static void DrawLootMenu(
        MonoGameTextScreen screen,
        PostCombatScreenSession session)
    {
        screen.Write(2, 1, 14, 0, "LOOT");
        screen.Write(
            2,
            3,
            10,
            0,
            Truncate(
                $"CURRENT {session.LootSession.CurrentCharacter?.Identity.Name ?? "-"}",
                36));
        var row = 5;
        var coins = Enum.GetValues<CoinType>();
        for (var index = 0; index < coins.Length; index++)
        {
            var coin = coins[index];
            var selected =
                index == session.LootSession.CoinSelection;
            screen.Write(
                2,
                row++,
                selected ? (byte)0 : (byte)7,
                selected ? (byte)15 : (byte)0,
                $"{coin,-8} {session.LootSession.Money[coin]}");
        }
        row++;
        if (session.LootSession.Items.Count == 0)
        {
            screen.Write(2, row, 7, 0, "NO ITEMS");
        }
        else
        {
            for (var index = 0;
                 index < session.LootSession.Items.Count &&
                 row < 18;
                 index++)
            {
                var selected =
                    index == session.LootSession.ItemSelection;
                screen.Write(
                    2,
                    row++,
                    selected ? (byte)0 : (byte)10,
                    selected ? (byte)15 : (byte)0,
                    Truncate(
                        ItemDisplayNameService.Format(
                            session.LootSession.Items[index],
                            session.LootSession.DetectsMagic),
                        36));
            }
        }
        screen.Write(
            2,
            20,
            8,
            0,
            Truncate(session.LootSession.Status, 36));
        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(
                "LEFT/RIGHT COIN  PAGE ITEM  M/I TAKE  V VIEW",
                36));
        screen.Write(
            2,
            23,
            10,
            0,
            session.LootSession.CanDetectMagic
                ? "UP/DOWN PARTY  P POOL  S SHARE  D DETECT"
                : "UP/DOWN PARTY  P POOL  S SHARE");
        screen.Write(
            2,
            24,
            8,
            0,
            "ENTER EXIT");
    }

    private static void DrawCharacterView(
        MonoGameTextScreen screen,
        PostCombatScreenSession session)
    {
        var character =
            session.LootSession.CurrentCharacter;
        if (character is null)
        {
            screen.Write(2, 5, 12, 0, "NO CHARACTER");
            return;
        }
        screen.Write(2, 1, 14, 0, "VIEW CHARACTER");
        screen.Write(
            2,
            3,
            14,
            0,
            Truncate(character.Identity.Name, 36));
        screen.Write(
            2,
            5,
            10,
            0,
            Truncate(
                $"{character.Identity.Race} " +
                character.Identity.CharacterClass,
                36));
        var row = 7;
        foreach (var ability in Enum.GetValues<Ability>())
        {
            screen.Write(
                2,
                row++,
                7,
                0,
                $"{ability,-12} " +
                character.Abilities[ability].Current);
        }
        screen.Write(
            2,
            row++,
            7,
            0,
            $"HP {character.CurrentHitPoints}/" +
            character.MaximumHitPoints);
        screen.Write(
            2,
            row++,
            7,
            0,
            $"ITEMS {character.Inventory.Count}");
        screen.Write(2, 24, 8, 0, "ENTER/ESC RETURN");
    }

    private static void DrawMoneyInput(
        MonoGameTextScreen screen,
        PostCombatScreenSession session)
    {
        screen.Write(2, 1, 14, 0, "TAKE MONEY");
        screen.Write(
            2,
            5,
            10,
            0,
            $"COIN {session.LootSession.SelectedCoin}");
        screen.Write(
            2,
            7,
            10,
            0,
            $"AVAILABLE " +
            session.LootSession.Money[
                session.LootSession.SelectedCoin]);
        screen.Write(
            2,
            9,
            15,
            0,
            $"AMOUNT {session.MoneyAmount}_");
        screen.Write(
            2,
            20,
            8,
            0,
            Truncate(session.LootSession.Status, 36));
        screen.Write(
            2,
            24,
            8,
            0,
            "TYPE AMOUNT  ENTER TAKE  ESC CANCEL");
    }

    private static void DrawAbandonConfirmation(
        MonoGameTextScreen screen,
        PostCombatScreenSession session)
    {
        screen.Write(2, 1, 14, 0, "LOOT");
        screen.Write(
            2,
            5,
            10,
            0,
            "There is still treasure left.");
        screen.Write(
            2,
            7,
            15,
            0,
            "Do you want to leave it?");
        screen.Write(
            2,
            11,
            session.AbandonSelected ? (byte)0 : (byte)10,
            session.AbandonSelected ? (byte)15 : (byte)0,
            "YES");
        screen.Write(
            2,
            13,
            session.AbandonSelected ? (byte)10 : (byte)0,
            session.AbandonSelected ? (byte)0 : (byte)15,
            "NO");
        screen.Write(
            2,
            24,
            8,
            0,
            Truncate(
                "LEFT/RIGHT SELECT  ENTER  ESC CANCEL",
                36));
    }

    private bool TryPressedDigit(out char digit)
    {
        for (var index = 0; index < 10; index++)
        {
            if (input.IsPressed(
                    (Keys)((int)Keys.D0 + index)))
            {
                digit = (char)('0' + index);
                return true;
            }
            if (input.IsPressed(
                    (Keys)((int)Keys.NumPad0 + index)))
            {
                digit = (char)('0' + index);
                return true;
            }
        }
        digit = default;
        return false;
    }

    private static string Truncate(
        string value,
        int maximum) =>
        value.Length <= maximum
            ? value
            : value[..maximum];
}
