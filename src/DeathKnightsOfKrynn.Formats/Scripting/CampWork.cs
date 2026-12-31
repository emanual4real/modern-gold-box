using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Camp;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// What the camp's rest and Fix run on outside a fight: the party as round creatures, the effect engine over an empty arena, and the game
/// clock (<see cref="GameTime"/>) over the zone's bytes. It lasts for the camp, as GDVars.healTicks and restTicks do (camp.pas:1306-1312).
/// </summary>
public sealed class CampWork
{
    private const ushort RestPeriodAddress = 0x7ED2;
    private const ushort InterruptChanceAddress = 0x7ED3;
    private const ushort MoonPhaseBase = 0x4B00 + 0x1F8;

    private readonly ScriptMachine machine;
    private readonly List<RoundCreature> creatures = [];

    internal CampWork(ScriptMachine machine, BaseItemTable? table, IRandom random)
    {
        this.machine = machine;
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var services = new FightAiServices(creatures, new CombatState(arena, [], [], [], []), table, 0, 0, 0, random,
            robeMoonPhase: robe => machine.Memory[(ushort)(MoonPhaseBase + robe)]);
        services.DownedOutsideFight = () => machine.MemberDowned?.Invoke();
        Engine = services.Effects;
        // The camp casts only spells with a camp target, none of which rolls an attack or looks for an adjacent enemy.
        Caster = new SpellCaster(Engine, (_, _) => true, _ => false);
        Caster.InitSpellFns();
        Time = new GameTime(Engine, creatures) { Backing = new ZoneClock(machine.Memory) };
    }

    public GameTime Time { get; }

    public EffectEngine Engine { get; }

    /// <summary>magic.pas:CastSpell's handlers (InitSpellFns) over the camp's engine.</summary>
    public SpellCaster Caster { get; }

    /// <summary>The party as the rules see it; read again after <see cref="Refresh"/>.</summary>
    public IReadOnlyList<RoundCreature> Creatures => creatures;

    /// <summary>Takes the party as it stands (the camp menus may have changed or reordered it) and the zone's rest period.</summary>
    public void Refresh()
    {
        creatures.Clear();
        creatures.AddRange(machine.Party.Select(member => new RoundCreature(member)));
        Time.RestPeriod = machine.Memory[RestPeriodAddress];
        Time.InterruptPercent = machine.Memory[InterruptChanceAddress];
    }

    /// <summary>Gives the machine what the rest or Fix changed in its members.</summary>
    public void Commit()
    {
        for (var index = 0; index < creatures.Count && index < machine.Party.Count; index++)
        {
            if (!ReferenceEquals(creatures[index].Character, machine.Party[index]))
            {
                machine.ReplaceMember(index, creatures[index].Character);
            }
        }
    }

    /// <summary>camp.pas:CampFixMenu over this party: the shared rules on its members, the camp's rest time and the engine's dice.</summary>
    public CampFixRules CreateFix() =>
        new([.. creatures.Select(creature => new DeathKnightsFixMember(creature, Engine, RemoveCurse))], Time.Rest,
            (count, sides) => Engine.Roll((byte)count, (byte)sides));

    // magic.pas:1845 SpellRemoveCurse on the member: the engine's messages are taken as notices.
    private IReadOnlyList<RestNotice> RemoveCurse(RoundCreature creature)
    {
        var messages = new NoticeMessages();
        Engine.State.SpellTargets.Clear();
        Engine.State.SpellTargets.Add(creature);
        var previous = Engine.Messages;
        Engine.Messages = messages;
        Caster.SpellRemoveCurse();
        Engine.Messages = previous;
        return messages.Notices;
    }

    // charhlp.pas:PrintNameStringAnim outside a fight is PrintCreatureMessage(creature, text, 10, True) (charhlp.pas:1306).
    private sealed class NoticeMessages : ICombatMessages
    {
        public List<RestNotice> Notices { get; } = [];

        public void CreatureMessage(RoundCreature creature, string message, bool pause) =>
            Notices.Add(new RestNotice.Creature(creature.Character, message, false));

        public void NameAnimation(RoundCreature creature, bool effect, string message) => CreatureMessage(creature, message, true);

        public void SpellLine(string message)
        {
        }
    }
}
