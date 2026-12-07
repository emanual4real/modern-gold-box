using System.Text.Json;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Saves;
using ModernGoldBox.Engine;

if (args.Length is < 1 or > 2)
{
    Console.Error.WriteLine(
        "Usage: InspectLegacySave <slot-a-directory> [round-trip-output-directory]");
    return 2;
}

var result = new LegacyGameSaveReader().Read(
    args[0],
    'A');
var session = result.Session;
var world = session.WorldState
    ?? throw new InvalidOperationException(
        "The loaded save has no world state.");
var members = session.Party.Members.Select(member =>
    new
    {
        member.Identity.Name,
        Race = member.Identity.Race.ToString(),
        Class = member.Identity.CharacterClass.ToString(),
        Npc = member.Identity.Npc,
        Status = member.Status.ToString(),
        InPlay = member.InPlay,
        CurrentHitPoints = member.CurrentHitPoints,
        MaximumHitPoints = member.MaximumHitPoints,
        member.Money,
        ItemCount = member.Inventory.Count,
        EquippedItems = member.Inventory
            .Where(item => item.Equipped)
            .Select(item => item.Name)
            .ToArray(),
        ClassLevels = member.Progression.ClassLevels.ToArray(),
        member.Progression.Experience,
    })
    .ToArray();
Console.WriteLine(JsonSerializer.Serialize(
    new
    {
        CharacterCount = result.Save.CharacterCount,
        CurrentCharacter = session.Party.Current?.Identity.Name,
        Clock = Enum.GetValues<GameClockUnit>()
            .ToDictionary(
                unit => unit.ToString(),
                unit => session.Clock[unit]),
        Party = members,
        World = new
        {
            world.CurrentDisk,
            world.MapX,
            world.MapY,
            world.OverlandX,
            world.OverlandY,
            world.Facing,
            world.WallAhead,
            world.MapEvent,
            world.PreviousLocationType,
            world.InterfaceState,
            WallIds = world.WallIds.ToArray(),
            WallSlots = world.WallSlots.ToArray(),
            world.GeoMapId,
            world.PreviousEclId,
            world.GameDelay,
            world.BankFlag,
            world.CombatResult,
            world.MonstersDefeated,
            world.MoveLocked,
            world.SearchFlags,
            world.SurpriseMask,
            world.AttackedAlly,
            world.PartyMovementModifier,
            world.PicturesEnabled,
            world.AnimationsEnabled,
            world.View3D,
        },
    },
    new JsonSerializerOptions
    {
        WriteIndented = true,
    }));

if (args.Length == 1)
{
    return 0;
}

Directory.CreateDirectory(args[1]);
new LegacyGameSaveWriter().Write(
    session,
    args[1],
    'A');
var reloaded =
    new LegacyGameSaveReader().Read(
        args[1],
        'A');
var restoredWorld = reloaded.Session.WorldState!;
var checks = new Dictionary<string, bool>
{
    ["zone0"] =
        result.Save.Zone0.SequenceEqual(
            reloaded.Save.Zone0),
    ["zone1"] =
        result.Save.Zone1.SequenceEqual(
            reloaded.Save.Zone1),
    ["zone2"] =
        result.Save.Zone2.SequenceEqual(
            reloaded.Save.Zone2),
    ["map"] =
        (world.MapX, world.MapY, world.Facing) ==
        (restoredWorld.MapX,
         restoredWorld.MapY,
         restoredWorld.Facing),
    ["walls"] =
        world.WallIds
            .ToArray()
            .SequenceEqual(
                restoredWorld.WallIds.ToArray()) &&
        world.WallSlots
            .ToArray()
            .SequenceEqual(
                restoredWorld.WallSlots.ToArray()),
    ["party"] =
        session.Party.Members
            .Select(member =>
                (member.Identity.Name,
                 member.Status,
                 member.CurrentHitPoints,
                 member.MaximumHitPoints,
                 member.Money,
                 member.Inventory.Count))
            .SequenceEqual(
                reloaded.Session.Party.Members
                    .Select(member =>
                        (member.Identity.Name,
                         member.Status,
                         member.CurrentHitPoints,
                         member.MaximumHitPoints,
                         member.Money,
                         member.Inventory.Count))),
    ["combat"] =
        (world.CombatResult,
         world.MonstersDefeated,
         world.BankFlag) ==
        (restoredWorld.CombatResult,
         restoredWorld.MonstersDefeated,
         restoredWorld.BankFlag),
};
Console.Error.WriteLine(
    JsonSerializer.Serialize(
        checks,
        new JsonSerializerOptions
        {
            WriteIndented = true,
        }));
return checks.Values.All(value => value)
    ? 0
    : 2;
