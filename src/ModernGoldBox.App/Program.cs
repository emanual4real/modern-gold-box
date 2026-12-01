using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Camp;

var party = new Party(
[
    new Character(
        new CharacterIdentity(new(1), "Demo character", Race.Human, CharacterClass.Fighter, 0, 0),
        new AbilityScores(),
        new SpellbookState()),
]);
var session = new CampSession(party);
var commands = new CampCommandService();
var presentation = new ConsoleCampPresentation(Console.In, Console.Out);

session.Enter();
Console.WriteLine("The party makes camp...");

while (session.IsActive)
{
    var command = presentation.ReadCommand();
    if (command is null)
    {
        Console.WriteLine("Unknown camp command.");
        continue;
    }

    var result = commands.Execute(session, command.Value);
    presentation.WriteResult(result);
    if (result.Request is not null && result.Request.Command is not CampCommand.Save and not CampCommand.Exit)
    {
        presentation.WriteUnsupportedRequest(result.Request);
    }
}
