using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>temple.pas:HealMenu (203-259) and the eleven services it runs over the camp's effect engine.</summary>
// PORT DEFECT: temple.pas:18-24 (ConfirmCureAnyway) ask the question in the middle of a service; the services here are not able to wait
// for a key, so a service runs once to find out whether it asks, and runs again after a Yes. Nothing a service does comes before its
// question, so the player sees the same thing.
public sealed partial class CampMenu
{
    // The host of the temple's services: the spell handlers go to the camp's caster, and a question is remembered for the screen.
    private sealed class TempleHost(CampWork work) : ITempleHost
    {
        public bool Answer { get; set; }

        public string? Asked { get; private set; }

        public bool ConfirmCureAnyway(RoundCreature creature, string message)
        {
            if (Answer)
            {
                return true;
            }
            Asked = message;
            return false;
        }

        public void RaiseDeadSpell(RoundCreature creature) => Cast(creature, work.Caster.SpellRaiseDead);

        public void RestorationSpell(RoundCreature creature) => Cast(creature, work.Caster.SpellRestoration);

        public void RemoveCurseSpell(RoundCreature creature) => Cast(creature, () => work.Caster.SpellRemoveCurse());

        // magic.pas handlers read their target from spellTargetState.targets[1].
        private void Cast(RoundCreature creature, Action handler)
        {
            work.Engine.State.SpellTargets.Clear();
            work.Engine.State.SpellTargets.Add(creature);
            handler();
        }
    }

    // temple.pas:HealMenu (203-259): the chosen service, with its question and messages in the message window.
    private IEnumerable<TempleStep> ServeTemple(int service)
    {
        var work = state.Work;
        work.Refresh();
        var creature = work.Creatures[Math.Max(state.CurrentIndex, 0)];
        var host = new TempleHost(work);
        var services = new TempleServices(work.Engine, host);
        var shown = new List<(RoundCreature Who, string Text)>();
        var previous = work.Engine.Messages;
        work.Engine.Messages = new CollectedMessages(shown);
        services.Choose(creature, service);
        work.Engine.Messages = previous;
        if (host.Asked is { } asked)
        {
            var who = state.Current!;
            yield return new TempleQuestion(c => DrawMessage(c, who, asked), ShopTempleScreen.CastAnywayPrompt, yes => host.Answer = yes);
            if (host.Answer)
            {
                work.Engine.Messages = new CollectedMessages(shown);
                services.Choose(creature, service);
                work.Engine.Messages = previous;
            }
        }
        work.Commit();
        foreach (var (who, line) in shown)
        {
            yield return new TempleNotice(c => DrawMessage(c, who.Character, line));
        }
    }
}
