using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;
using Krynn.Core.Developer;
using ModernGoldBox.Core.Developer;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests.Developer;

public sealed class DeveloperCommandExecutorTests
{
    private readonly DeveloperCommandExecutor executor = new(
        new BaseItemCatalog(
        [
            new(new(18), Definition(hands: 1)),
            new(new(36), Definition(hands: 0)),
            new(new(5), Definition(hands: 1)),
        ]));

    [Fact]
    public void GiveAddsAnIdentifiedItemWithTableWeightAndANewId()
    {
        var party = CreateParty();
        var fighter = party.Members[0];
        fighter.AddItem(new Item(new(4), "Old", new(18), new StandardItemData(0, 0, 0)) { Weight = 60 });

        var result = executor.Execute(party, "give 1 item 18 plus 2");

        Assert.True(result.Succeeded);
        Assert.True(result.Changed);
        var item = fighter.Inventory[^1];
        Assert.Equal(new ItemId(5), item.Id);
        Assert.Equal(new ItemTypeId(18), item.Type);
        Assert.Equal(2, item.Plus);
        // RandomItemGenerator's source tables: long sword weighs 60 and a
        // weapon is worth 1000 per plus; name parts are "+2" "Long Sword".
        Assert.Equal(60, item.Weight);
        Assert.Equal(2000, item.Value);
        Assert.Equal(112, item.SecondNameId);
        Assert.Equal(18, item.ThirdNameId);
        Assert.Equal(0, item.UnidentifiedMask);
        Assert.False(item.Equipped);
        Assert.Equal(2, fighter.Runtime.ItemCount);
        Assert.Equal(120, fighter.Runtime.Encumbrance);
    }

    [Fact]
    public void GiveUsesTableQuantityAndArmorNameLayout()
    {
        var party = CreateParty();

        executor.Execute(party, "give 1 item 5");
        executor.Execute(party, "give 1 item 36 plus 1");

        var darts = party.Members[0].Inventory[0];
        Assert.Equal(20, darts.Quantity);
        var plate = party.Members[0].Inventory[1];
        Assert.Equal((111, 47, 36), (plate.FirstNameId, plate.SecondNameId, plate.ThirdNameId));
        Assert.Equal(450, plate.Weight);
    }

    [Fact]
    public void GiveRejectsTypesWithoutDefinitionsAndChangesNothing()
    {
        var party = CreateParty();

        var result = executor.Execute(party, "give all item 99");

        Assert.False(result.Succeeded);
        Assert.False(result.Changed);
        Assert.All(party.Members, member => Assert.Empty(member.Inventory));
    }

    [Fact]
    public void GiveWarnsPastTheItemLimitButStillAdds()
    {
        var party = CreateParty();
        for (var index = 0; index < 16; index++)
        {
            executor.Execute(party, "give 1 item 5 qty 0");
        }

        var result = executor.Execute(party, "give 1 item 5 qty 0");

        Assert.True(result.Succeeded);
        Assert.Equal(17, party.Members[0].Inventory.Count);
        Assert.Contains("exceeds the limit", result.Lines[0]);
    }

    [Fact]
    public void TakeRemovesByPositionAndRecalculates()
    {
        var party = CreateParty();
        executor.Execute(party, "give 1 item 18");
        executor.Execute(party, "give 1 item 36");

        var result = executor.Execute(party, "take 1 item 1");

        Assert.True(result.Succeeded);
        var remaining = Assert.Single(party.Members[0].Inventory);
        Assert.Equal(new ItemTypeId(36), remaining.Type);
        Assert.Equal(450, party.Members[0].Runtime.Encumbrance);
        Assert.False(executor.Execute(party, "take 1 item 5").Succeeded);
    }

    [Fact]
    public void LearnMemorizeAndForgetChangeTheSpellbook()
    {
        var party = CreateParty();
        var cleric = party.Members[1];

        Assert.True(executor.Execute(party, "learn 2 cure light wounds").Succeeded);
        Assert.True(cleric.Spells.Known[2]);
        Assert.True(executor.Execute(party, "memorize Elis 1").Succeeded);
        Assert.True(executor.Execute(party, "mem elistan Cure Light Wounds").Succeeded);

        var memorized = cleric.Spells.Memorized.Where(slot => slot is not null).ToArray();
        Assert.Equal([new SpellId(SpellKind.BlessCleric), new SpellId(SpellKind.CureLightWounds)], memorized.Select(slot => slot!.Spell));
        Assert.All(memorized, slot => Assert.False(slot!.Pending));

        // KnownSpellDefinitions names two spells "Bless" (#1 and #105), so
        // the name alone is ambiguous and the reply lists the ids.
        var ambiguous = executor.Execute(party, "forget 2 bless");
        Assert.False(ambiguous.Succeeded);
        Assert.Contains("Bless #105", ambiguous.Lines[0]);
        Assert.True(executor.Execute(party, "forget 2 1").Succeeded);
        Assert.False(executor.Execute(party, "forget 2 1").Succeeded);
        Assert.True(executor.Execute(party, "unlearn 2 3").Succeeded);
        Assert.False(cleric.Spells.Known[2]);
    }

    [Fact]
    public void UnknownSpellFailsWithoutChanges()
    {
        var party = CreateParty();

        var result = executor.Execute(party, "learn all no such spell");

        Assert.False(result.Succeeded);
        Assert.All(party.Members, member => Assert.DoesNotContain(true, member.Spells.Known));
    }

    [Fact]
    public void SettingConstitutionRebuildsMaximumHitPoints()
    {
        var party = CreateParty();
        var fighter = party.Members[0];

        var result = executor.Execute(party, "set 1 con 17");

        // fxengine.pas:792-812: a fighter gets (CON - 14) hit points per
        // level for CON 15..19, added to the rolled hit points.
        Assert.True(result.Succeeded);
        Assert.Equivalent(new AbilityScore(17, 17), fighter.Abilities[Ability.Constitution]);
        Assert.Equal(13, fighter.MaximumHitPoints);
        Assert.Equal(13, fighter.CurrentHitPoints);
    }

    [Fact]
    public void SettingStrengthStoresExceptionalStrength()
    {
        var party = CreateParty();
        var fighter = party.Members[0];

        executor.Execute(party, "set 1 str 18 76");

        Assert.Equivalent(new AbilityScore(18, 18), fighter.Abilities[Ability.Strength]);
        Assert.Equal(76, fighter.Progression.BaseExceptionalStrength);
        Assert.Equal(76, fighter.Progression.ExceptionalStrength);
    }

    [Fact]
    public void SettingMaximumHitPointsSurvivesConstitutionRecalculation()
    {
        var party = CreateParty();
        var fighter = party.Members[0];

        executor.Execute(party, "set 1 maxhp 30");
        new AbilityRecalculationService().Recalculate(fighter, Ability.Constitution);

        Assert.Equal(30, fighter.MaximumHitPoints);
        Assert.Equal(10, fighter.CurrentHitPoints);
    }

    [Fact]
    public void SetsLevelExperienceMoneyAndStatusForEveryone()
    {
        var party = CreateParty();

        Assert.True(executor.Execute(party, "set all level fighter 5").Succeeded);
        Assert.True(executor.Execute(party, "set all xp 20000").Succeeded);
        Assert.True(executor.Execute(party, "set all steel 250").Succeeded);
        Assert.True(executor.Execute(party, "set 2 status dying").Succeeded);

        Assert.All(party.Members, member =>
        {
            Assert.Equal(5, member.Progression.ClassLevels[2]);
            Assert.Equal(20000, member.Progression.Experience);
            Assert.Equal(250, member.Money.Steel);
        });
        Assert.Equal(CreatureStatus.Dying, party.Members[1].Status);
        Assert.Equal(CreatureStatus.Okay, party.Members[0].Status);
    }

    [Fact]
    public void HealRestoresHitPointsAndStatus()
    {
        var party = CreateParty();
        var cleric = party.Members[1];
        cleric.CurrentHitPoints = 0;
        cleric.Status = CreatureStatus.Unconscious;

        executor.Execute(party, "heal all");

        Assert.Equal(cleric.MaximumHitPoints, cleric.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Okay, cleric.Status);
    }

    [Theory]
    // magic.pas:1566-1569, 1597-1600, 1735-1738; effhndlr.pas:1425;
    // magic.pas:1163-1166: each cause routine's effect id and onRemove.
    [InlineData("blind", 33, 0)]
    [InlineData("disease", 34, 1)]
    [InlineData("curse", 36, 0)]
    [InlineData("poison", 55, 0)]
    [InlineData("held", 52, 0)]
    public void EffectAddUsesTheSourceCauseValuesForAliases(string alias, byte id, byte onRemove)
    {
        var party = CreateParty();

        var result = executor.Execute(party, $"effect add 1 {alias}");

        Assert.True(result.Changed);
        var effect = Assert.Single(party.Members[0].Effects);
        Assert.Equal(new ActiveEffect(EffectId.FromChampions(id), 0, 255, onRemove), effect);
        Assert.Empty(party.Members[1].Effects);
    }

    [Fact]
    public void EffectAddTakesIdNameAndOptions()
    {
        var party = CreateParty();

        executor.Execute(party, "effect add all cause b duration 12 strength 4 onremove");
        executor.Execute(party, "effect add 2 39");

        Assert.All(party.Members, member => Assert.Equal(
            new ActiveEffect(KnownEffectIds.Blind, 12, 4, 1),
            member.Effects[0]));
        Assert.Equal(KnownEffectIds.Hasted, party.Members[1].Effects[1].Id);
    }

    [Fact]
    public void EffectAddReplacesATimedFirstCopyButNotAPermanentOne()
    {
        // fxengine.pas:1046-1048: only a first copy with duration > 0 goes.
        var party = CreateParty();
        var fighter = party.Members[0];

        executor.Execute(party, "effect add 1 blind duration 5");
        executor.Execute(party, "effect add 1 blind");
        Assert.Equal([(ushort)0], fighter.Effects.Select(effect => effect.Duration));

        executor.Execute(party, "effect add 1 blind duration 9");
        Assert.Equal([(ushort)0, (ushort)9], fighter.Effects.Select(effect => effect.Duration));
    }

    [Fact]
    public void EffectRemoveTakesTheFirstCopyOrAll()
    {
        var party = CreateParty();
        var fighter = party.Members[0];
        fighter.AddEffect(new(KnownEffectIds.Cursed, 0, 255, 0));
        fighter.AddEffect(new(KnownEffectIds.Cursed, 0, 255, 0));
        fighter.AddEffect(new(KnownEffectIds.Cursed, 0, 255, 0));

        Assert.True(executor.Execute(party, "effect remove 1 curse").Changed);
        Assert.Equal(2, fighter.Effects.Count);

        var result = executor.Execute(party, "effect remove 1 36 all");
        Assert.Empty(fighter.Effects);
        Assert.Equal(["Stannis: lost 2 copies of Bestow Curse #36."], result.Lines);

        var missing = executor.Execute(party, "effect remove 1 blind");
        Assert.False(missing.Succeeded);
        Assert.False(missing.Changed);
    }

    [Theory]
    [InlineData("effect add 1 0", "Effect id must be 1 to 255.")]
    [InlineData("effect add all nothing", "No effect matches 'nothing'.")]
    public void BadEffectLeavesThePartyUnchanged(string line, string message)
    {
        var party = CreateParty();

        var result = executor.Execute(party, line);

        Assert.False(result.Succeeded);
        Assert.Equal([message], result.Lines);
        Assert.All(party.Members, member => Assert.Empty(member.Effects));
    }

    [Fact]
    public void AmbiguousEffectNameListsIds()
    {
        // Effects 34 and 44 are both named Cause Disease.
        var result = executor.Execute(CreateParty(), "effect add 1 cause disease");

        Assert.False(result.Succeeded);
        Assert.Contains("#34", result.Lines[0]);
        Assert.Contains("#44", result.Lines[0]);
    }

    [Theory]
    [InlineData("show 3", "Party position must be 1 to 2.")]
    [InlineData("show zed", "No party member matches 'zed'.")]
    public void ReportsBadMemberSelection(string line, string message)
    {
        var result = executor.Execute(CreateParty(), line);

        Assert.False(result.Succeeded);
        Assert.Equal([message], result.Lines);
    }

    [Fact]
    public void AmbiguousNamePrefixIsRejected()
    {
        var party = CreateParty();
        party.Add(CreateCharacter(3, "Sturm", CharacterClass.Fighter));

        Assert.False(executor.Execute(party, "show st").Succeeded);
        Assert.True(executor.Execute(party, "show stu").Succeeded);
    }

    [Fact]
    public void ShowAndPartyListMembersWithoutChanging()
    {
        var party = CreateParty();
        executor.Execute(party, "give 1 item 18 plus 1");

        var show = executor.Execute(party, "show 1");
        var list = executor.Execute(party, "party");

        Assert.False(show.Changed);
        Assert.Contains(show.Lines, line => line.Contains("item type 18 +1") && line.Contains("id 1"));
        Assert.Equal(2, list.Lines.Count);
        Assert.StartsWith("1. Stannis", list.Lines[0]);
    }

    [Fact]
    public void ItemNamerIsUsedForDisplay()
    {
        var named = new DeveloperCommandExecutor(
            new BaseItemCatalog([new(new(18), Definition(hands: 1))]),
            itemName: item => $"named {item.Type.Value}");
        var party = CreateParty();

        var result = named.Execute(party, "give 1 item 18");

        Assert.Contains("named 18", result.Lines[0]);
    }

    // Only okay and animated characters can act, so casting and rest see the status the console set.
    [Theory]
    [InlineData("unconscious", false)]
    [InlineData("dead", false)]
    [InlineData("animated", true)]
    [InlineData("okay", true)]
    public void SettingAStatusAlsoSetsWhetherTheMemberCanAct(string status, bool inPlay)
    {
        var party = CreateParty();

        Assert.True(executor.Execute(party, $"set 1 status {status}").Succeeded);

        Assert.Equal(inPlay, party.Members[0].InPlay);
    }

    [Fact]
    public void HealPutsADownedMemberBackInPlay()
    {
        var party = CreateParty();
        executor.Execute(party, "set 1 status unconscious");

        executor.Execute(party, "heal 1");

        Assert.True(party.Members[0].InPlay);
    }

    private static Party CreateParty() =>
        new(
        [
            CreateCharacter(1, "Stannis", CharacterClass.Fighter),
            CreateCharacter(2, "Elistan", CharacterClass.Cleric),
        ]);

    private static Character CreateCharacter(int id, string name, CharacterClass characterClass)
    {
        var character = new Character(
            new(new(id), name, Race.Human, characterClass, 0, 0),
            new(),
            new());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] = new(10, 10);
        }

        character.Progression.SetClassLevel((int)characterClass, 1);
        character.Progression.RolledHitPoints = 10;
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        return character;
    }

    private static BaseItemDefinition Definition(byte hands) =>
        new(0, hands, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}
