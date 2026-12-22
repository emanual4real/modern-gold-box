using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>What a knight's petition for the next order finds (KnightPromotionMenu).</summary>
public enum KnightPromotion
{
    /// <summary>Not a knight, or already of the Rose: the menu is not shown.</summary>
    None,

    TooInexperienced,

    DoesNotQualify,

    /// <summary>"may become a Knight of the Sword (or Rose)".</summary>
    MayBecome,
}

/// <summary>chargen.pas (DKK): the rules under the party menu: removing a member, the default icon, the hit-point floor, the starting kit and a knight's order.</summary>
public static class CharGenRules
{
    private const int Cleric = 0;
    private const int Fighter = 2;
    private const int Paladin = 3;
    private const int Ranger = 4;
    private const int Mage = 5;
    private const int Thief = 6;
    private const int Knight = 7;

    /// <summary>gdconsts.pas:startingItems (234): by item class 1..5 (rows 0..4) and place 1..4.</summary>
    public static readonly byte[][] StartingItems =
    [
        [83, 48, 10, 0], [44, 48, 10, 0], [85, 86, 91, 28], [44, 48, 84, 0], [82, 87, 0, 0],
    ];

    /// <summary>gdconsts.pas:knightRequirements (237): the stat floors to petition for the Sword (row 0) or the Rose (row 1).</summary>
    public static readonly byte[][] KnightRequirements = [[12, 9, 13, 9, 10, 3], [15, 10, 13, 12, 15, 3]];

    /// <summary>
    /// chargen.pas:RemoveCreature (1284-): unlinks the member at <paramref name="current"/> from the party. Its predecessor, or else the new head,
    /// becomes the current member. A member not in the roster is left untouched.
    /// </summary>
    /// <param name="keepCount">True leaves the party size alone.</param>
    /// <returns>The new current index (-1 for an empty party) and party size.</returns>
    // Unimplemented: freeing the icon animation (freeIcon) and the record; they are memory.
    public static (int Current, int PartySize) RemoveCreature(IList<DeathKnightsCharacter> party, int current, int partySize, bool keepCount)
    {
        if (party.Count == 0 || current < 0 || current >= party.Count)
        {
            return (current, partySize);
        }

        party.RemoveAt(current);
        var size = keepCount ? partySize : partySize - 1;
        var next = current > 0 ? current - 1 : 0;
        return (party.Count == 0 ? -1 : next, size);
    }

    /// <summary>chargen.pas:SetDefaultIcon (1314-): the icon head by race, gender and size, and the body by class.</summary>
    public static DeathKnightsCharacter SetDefaultIcon(DeathKnightsCharacter character)
    {
        var levels = character.Progression.ClassLevels;
        var size = character.Appearance.IconSize;
        byte head;
        if (character.Identity.Race == Race.Kender)
        {
            head = 3;
        }
        else if (character.Identity.Gender == 1)
        {
            head = (byte)(size == 2 ? 9 : 7);
        }
        else
        {
            head = (byte)(size == 2 ? 5 : 0);
        }

        byte body;
        if (levels[Cleric] > 0)
        {
            body = 23;
        }
        else if (levels[Ranger] > 0)
        {
            body = 1;
        }
        else if (levels[Knight] > 0 || levels[Paladin] > 0 || levels[Fighter] > 0)
        {
            body = 24;
        }
        else if (levels[Mage] > 0)
        {
            body = 29;
        }
        else
        {
            body = 5;
        }

        return character with { Appearance = character.Appearance with { IconHead = head, IconBody = body } };
    }

    /// <summary>
    /// chargen.pas:HpMinimum (1613-): the average of the class levels (a ranger and a knight count one more) and each class's Constitution
    /// bonus, over the number of classes; 1 when a negative adjustment would take it to nothing.
    /// </summary>
    // SOURCE DEFECT (C# requirement): chargen.pas:1636-1642 divide by the class count, which is 0 for a character with no class levels (a
    // run-time error); the minimum is 1 here.
    public static byte HpMinimum(DeathKnightsCharacter character)
    {
        var classCount = 0;
        var adjustment = 0;
        byte total = 0;
        for (var classIndex = 0; classIndex <= 7; classIndex++)
        {
            var level = character.Progression.ClassLevels[classIndex];
            if (level > 0)
            {
                total = unchecked((byte)(total + level));
                classCount++;
                if (classIndex is Ranger or Knight)
                {
                    total++;
                }

                adjustment += ClassCalculator.ClassConHpBonus(character, (byte)classIndex);
            }
        }

        if (classCount == 0)
        {
            return 1;
        }

        if (adjustment < 0)
        {
            return total > Math.Abs(adjustment) + classCount ? (byte)((total + adjustment) / classCount) : (byte)1;
        }

        return (byte)((total + adjustment) / classCount);
    }

    /// <summary>
    /// chargen.pas:CreateStartingItems (1833-): the four starting items of the character's item class (knight 1, fighter, ranger or paladin 2,
    /// thief 3, cleric 4, else 5; a cleric thief takes the cleric's first), each put at the front of the items, readied unless it is kind 91,
    /// then the statistics are worked out and the item count is set to 3.
    /// </summary>
    /// <param name="templates">GDVars.itemTemplates by kind: null where the kind is 255 (none).</param>
    public static DeathKnightsCharacter CreateStartingItems(
        DeathKnightsCharacter character, Func<int, Item?> templates, BaseItemTable table, byte partyMoveModifier)
    {
        var levels = character.Progression.ClassLevels;
        int itemClass;
        if (levels[Knight] > 0)
        {
            itemClass = 1;
        }
        else if (levels[Fighter] > 0 || levels[Ranger] > 0 || levels[Paladin] > 0)
        {
            itemClass = 2;
        }
        else if (levels[Thief] > 0)
        {
            itemClass = 3;
        }
        else if (levels[Cleric] > 0)
        {
            itemClass = 4;
        }
        else
        {
            itemClass = 5;
        }

        var items = character.Items.ToList();
        for (var place = 1; place <= 4; place++)
        {
            var kind = itemClass == 3 && place == 1 && levels[Cleric] > 0 ? StartingItems[3][0] : StartingItems[itemClass - 1][place - 1];
            if (kind != 0 && templates(kind) is { } template)
            {
                var item = template with { UnidentifiedMask = (byte)(template.UnidentifiedMask & 0xF8) };
                if (kind != 91)
                {
                    item = item with { Equipped = true };
                }

                items.Insert(0, item);
            }
        }

        character = CharacterStats.Recalculate(character with { Items = items }, table, partyMoveModifier).Character;
        return character with { ItemCount = 3 };
    }

    /// <summary>chargen.pas:KnightPromotionMenu (1914-): what the petition for the next order finds for a knight of the Crown (1) or the Sword (2).</summary>
    public static KnightPromotion Petition(DeathKnightsCharacter character)
    {
        var level = character.Progression.ClassLevels[Knight];
        var order = character.Identity.KnightOrder;
        if (level == 0 || order is not (1 or 2))
        {
            return KnightPromotion.None;
        }

        var (minimumLevel, row, experienceRow, experienceIndex) = order == 1 ? (3, 0, 4, 2) : (4, 1, 5, 3);
        if (level < minimumLevel || character.Progression.Experience < ClassTables.ClassProgression[experienceRow].Experience[experienceIndex])
        {
            return KnightPromotion.TooInexperienced;
        }

        for (var stat = 0; stat < 6; stat++)
        {
            if (character.Abilities[stat].Base < KnightRequirements[row][stat])
            {
                return KnightPromotion.DoesNotQualify;
            }
        }

        return KnightPromotion.MayBecome;
    }

    /// <summary>
    /// chargen.pas:AdvanceKnightOrder (1882-): takes a knight back a level when its experience no longer reaches it for its order, with the hit
    /// points that level gave, then moves it to the next order and works its class values and level-up flag out again.
    /// </summary>
    // SOURCE DEFECT: chargen.pas:1899 takes the Constitution adjustment from the current character, not the knight given; the same character
    // when the menu calls it, so the knight's own here.
    public static DeathKnightsCharacter AdvanceKnightOrder(DeathKnightsCharacter character, BaseItemTable? table)
    {
        var oldLevel = character.Progression.ClassLevels[Knight];
        var thresholdClass = character.Identity.KnightOrder == 1 ? 4 : 5;
        if (oldLevel is >= 1 and <= 17 && ClassTables.ClassProgression[thresholdClass].Experience[oldLevel - 1] > character.Progression.Experience)
        {
            var levels = character.Progression.ClassLevels.ToArray();
            levels[Knight]--;
            byte loss;
            int adjustment;
            if (oldLevel > 9)
            {
                loss = 2;
                adjustment = 0;
            }
            else
            {
                loss = (byte)(character.HitPoints.BaseMaximum / (oldLevel + 1));
                adjustment = ClassCalculator.ClassConAdj(character, Knight);
            }

            var hp = character.HitPoints with
            {
                BaseMaximum = unchecked((byte)(character.HitPoints.BaseMaximum - loss)),
                Maximum = unchecked((byte)(character.HitPoints.Maximum - (loss + adjustment))),
            };
            if (hp.Current >= hp.Maximum)
            {
                hp = hp with { Current = hp.Maximum };
            }

            character = character with { Progression = character.Progression with { ClassLevels = levels }, HitPoints = hp };
        }

        character = character with { Identity = character.Identity with { KnightOrder = (byte)(character.Identity.KnightOrder + 1) } };
        character = ClassCalculator.RecalcClassStats(character, table);
        return character with { Progression = character.Progression with { LevelUpReady = (byte)(CharacterRules.CanLevelUp(character) ? 1 : 0) } };
    }
}
