using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Tests;

// Expectations come from combat.pas:AgingDeaths (DKK 123-185) and gdconsts.pas (DKK 908-928).
public sealed class AgingDeathsTests
{
    private sealed class Member(string name, int age, bool female = false)
    {
        public string Name { get; } = name;
        public int Age { get; } = age;
        public bool Female { get; } = female;
        public CreatureStatus Status { get; set; } = CreatureStatus.Okay;
    }

    private static IReadOnlyList<string> Pages(params Member[] party)
    {
        var events = AgingDeaths.Walk(
            party,
            _ => true,
            member => member.Status,
            member => (Race.Human, member.Age),
            member => member.Status == CreatureStatus.Okay,
            member => member.Status = CreatureStatus.Gone);
        return AgingDeaths.Pages(events, member => member.Name, member => member.Female).Select(page => page.Text).ToArray();
    }

    [Fact]
    public void AMemberNearTheLimitIsOnlyWarned() =>
        Assert.Equal(["who is looking very old"], Pages(new Member("Tam", 111)));

    // DECIDED (user, 2026-12-25): a space follows the pronoun, which combat.pas:160 leaves out.
    [Fact]
    public void ADeathWithOneWitnessShowsFourPages() =>
        Assert.Equal(
            [
                "the strain of the last battle has worn heavily on Old.  ",
                "she breathes deeply one last time and crumples to the ground.",
                "dies from age",
                "Tam weeps at the loss of such a venerable companion.",
            ],
            Pages(new Member("Old", 121, female: true), new Member("Tam", 20)));

    // combat.pas:148-164: the member dies after the second window, as the death message is reached.
    [Fact]
    public void TheMemberDiesBetweenTheSecondWindowAndTheDeathMessage()
    {
        var old = new Member("Old", 121);
        var events = AgingDeaths.Walk(
            [old],
            _ => true,
            member => member.Status,
            member => (Race.Human, member.Age),
            _ => false,
            member => member.Status = CreatureStatus.Gone);
        using var pages = AgingDeaths.Pages(events, member => member.Name, _ => false).GetEnumerator();

        Assert.True(pages.MoveNext() && pages.MoveNext());
        Assert.Equal(CreatureStatus.Okay, old.Status);
        Assert.True(pages.MoveNext());
        Assert.Equal(AgingPageKind.Death, pages.Current.Kind);
        Assert.Equal(CreatureStatus.Gone, old.Status);
    }

    [Fact]
    public void WithNoOneLeftNoOneWitnessesIt() =>
        Assert.Equal("Sadly, no party member witnesses the passing of the champion.", Pages(new Member("Old", 121))[^1]);

    [Fact]
    public void SeveralWitnessesSearchTheBody() =>
        Assert.Equal(
            " The remaining party members are overcome with grief as they search Old's body for valuables.",
            Pages(new Member("Old", 121), new Member("Tam", 20), new Member("Kit", 20))[^1]);
}
