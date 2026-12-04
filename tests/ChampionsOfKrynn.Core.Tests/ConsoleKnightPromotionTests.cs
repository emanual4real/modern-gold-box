using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleKnightPromotionTests
{
    // chargen.pas:1929-1942 and 1960-1962. The Sword needs level 3 and 12000
    // (gdconsts.pas:1054); the Rose needs level 4 and 27000
    // (gdconsts.pas:1057). Only the Sword text ends with a period.
    [Theory]
    [InlineData(1, 3, 11999, "sword", "Sturm is too inexperienced.")]
    [InlineData(2, 4, 26999, "rose", "Sturm is too inexperienced")]
    public void InexperiencedKnightsSeeTheirOrdersMessage(
        byte order,
        sbyte level,
        int experience,
        string orderName,
        string message)
    {
        var knight = CreateKnight(order, level, experience);
        using var output = new StringWriter();

        new ConsoleKnightPromotion().Run(
            knight,
            new StringReader(string.Empty),
            output);

        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "Sturm",
                "is petitioning to become a",
                $"Knight Of The {orderName}",
                message,
                string.Empty),
            output.ToString());
        Assert.Equal(order, knight.Identity.KnightOrder);
    }

    // chargen.pas:1945-1949: a base score below swordReq (gdconsts.pas:287-288).
    [Fact]
    public void UnqualifiedKnightIsRefused()
    {
        var knight = CreateKnight(1, 3, 12000);
        knight.Abilities[Ability.Strength] = new(11, 11);
        using var output = new StringWriter();

        new ConsoleKnightPromotion().Run(
            knight,
            new StringReader(string.Empty),
            output);

        Assert.EndsWith(
            "Sturm does not qualify." + Environment.NewLine,
            output.ToString());
        Assert.Equal(1, knight.Identity.KnightOrder);
    }

    // chargen.pas:1951-1954 and 1979-1988: a qualified knight is offered
    // Change, and only Change advances the order.
    [Theory]
    [InlineData("\n", 1)]
    [InlineData("C\n", 2)]
    public void QualifiedKnightChangesOnlyWhenChosen(
        string response,
        byte expectedOrder)
    {
        var knight = CreateKnight(1, 3, 12000);
        using var output = new StringWriter();

        new ConsoleKnightPromotion().Run(
            knight,
            new StringReader(response),
            output);

        Assert.Contains(
            string.Join(
                Environment.NewLine,
                "Sturm may become a",
                "Knight Of The Sword"),
            output.ToString());
        Assert.Equal(expectedOrder, knight.Identity.KnightOrder);
    }

    // chargen.pas:1924-1925.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(10, 3)]
    public void OtherClassesAndRoseKnightsGetNoMessage(
        sbyte level,
        byte order)
    {
        var character = CreateKnight(order, level, 999_999);
        using var output = new StringWriter();

        new ConsoleKnightPromotion().Run(
            character,
            new StringReader("C\n"),
            output);

        Assert.Empty(output.ToString());
        Assert.Equal(order, character.Identity.KnightOrder);
    }

    private static Character CreateKnight(
        byte order,
        sbyte level,
        int experience)
    {
        var character = new Character(
            new(
                new(1),
                "Sturm",
                Race.Human,
                CharacterClass.Knight,
                0,
                0)
            {
                KnightOrder = order,
            },
            new(),
            new());
        byte[] swordRequirements = [12, 9, 13, 9, 10, 3];
        for (var index = 0; index < 6; index++)
        {
            character.Abilities[(Ability)index] = new(
                swordRequirements[index],
                swordRequirements[index]);
        }

        character.Progression.SetClassLevel(7, level);
        character.Progression.Experience = experience;
        character.Progression.RolledHitPoints = 20;
        character.MaximumHitPoints = 20;
        character.CurrentHitPoints = 20;
        return character;
    }
}
