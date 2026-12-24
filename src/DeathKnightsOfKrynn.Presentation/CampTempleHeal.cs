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
    public const string HealWord = "Heal";
    public const string CastAnywayPrompt = "cast cure anyway? ";

    private int healIndex;
    private int healTop;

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

    private IEnumerable<bool> HealFlow(IndexedCanvas canvas)
    {
        var rows = TempleServices.ServiceNames().Select(name => new VerticalMenuRow(name, false)).ToList();
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        frames.DrawRowDivider(canvas, state.MoonPhases);
        healIndex = 0;
        healTop = 0;
        while (true)
        {
            var character = state.Current!;
            CanvasText.ClearRect(canvas, 1, 19, 38, 19);
            text.DisplayString(canvas, 1, 19, White, 0, character.Identity.Name);
            var hp = character.HitPoints;
            var current = hp.Current.ToString();
            text.DisplayString(canvas, 18, 19, hp.Current != hp.Maximum ? LightMagenta : White, 0, current);
            text.DisplayString(canvas, current.Length + 18, 19, White, 0, "/" + hp.Maximum);
            text.DisplayString(canvas, 1, 1, White, 0, character.Identity.Name + TempleServices.HowCanWeHelp);
            coinResult = -1;
            menu.Menu.EnableChoices(0);
            menu.Menu.SelectedChoice = 1;
            mode = Mode.Coin;
            if (vertical.Open(canvas, "", HealWord, rows, 2, 3, 38, 15, true, 0, healTop, healIndex, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0 || coinResult >= rows.Count)
            {
                yield break;
            }
            healIndex = vertical.Index;
            healTop = vertical.Top;
            foreach (var step in ServiceFlow(canvas, coinResult))
            {
                yield return step;
            }
        }
    }

    private IEnumerable<bool> ServiceFlow(IndexedCanvas canvas, int service)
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
            BeginMessage(canvas, state.Current!, asked, false);
            menu.OpenYesNo(canvas, CastAnywayPrompt, 1);
            mode = Mode.Question;
            yield return true;
            PartyPanel.ClearMessageWindow(canvas, state.Interface);
            if (questionYes)
            {
                host.Answer = true;
                work.Engine.Messages = new CollectedMessages(shown);
                services.Choose(creature, service);
                work.Engine.Messages = previous;
            }
        }
        work.Commit();
        foreach (var (who, line) in shown)
        {
            BeginMessage(canvas, who.Character, line);
            yield return true;
        }
    }
}
