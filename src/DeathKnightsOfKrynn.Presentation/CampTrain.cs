using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:TrainingMenu (1646-1816): the party menu's Train Character, on the shared <see cref="TrainingScreen"/>.</summary>
public sealed partial class CampMenu
{
    private IModalScreen? modal;

    // A flow waits on a shared screen until it stops taking input.
    private bool BeginModal(FlowScreen screen, IndexedCanvas canvas)
    {
        screen.Open(canvas);
        modal = screen;
        mode = Mode.Modal;
        return screen.TakesInput;
    }

    private void ModalAnswered(IndexedCanvas canvas)
    {
        if (!modal!.TakesInput)
        {
            Resume(canvas);
        }
    }

    private IEnumerable<bool> TrainCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is null)
        {
            yield break;
        }
        if (BeginModal(new TrainingScreen(text, state.Interface, new TrainingHost(this, state, panel, frames)), canvas))
        {
            yield return true;
        }
    }

    private sealed class TrainingHost(CampMenu camp, ICampState state, PartyPanel panel, DkkFrames frames) : ITrainingHost
    {
        private byte allowed;
        private IReadOnlyList<byte> spellIds = [];

        private DeathKnightsCharacter Member => state.Current!;

        public TrainingOffer Plan()
        {
            var plan = CharacterTraining.Plan(Member, state.TrainMask);
            if (!ReferenceEquals(plan.Character, Member))
            {
                state.Current = plan.Character;
            }
            allowed = plan.Allowed;
            var refusal = plan.Outcome switch
            {
                TrainingOutcome.Unconscious => TrainingRefusal.Unconscious,
                TrainingOutcome.ClassNotTrained => TrainingRefusal.ClassNotTrained,
                TrainingOutcome.NotEnoughExperience => TrainingRefusal.NotEnoughExperience,
                _ => TrainingRefusal.None,
            };
            return new TrainingOffer(refusal, refusal != TrainingRefusal.None
                ? []
                : [.. CharacterTraining.Becoming(Member, allowed).Select(gain => gain.Level + " " + CharacterCreation.ClassNames[gain.ClassId])]);
        }

        public int NameLength => Member.Identity.Name.Length;

        public void DrawName(IndexedCanvas canvas, int column, int row) =>
            panel.DisplayCreatureName(canvas, Member, column, row, false, state.Interface);

        public bool LevelUp() =>
            CharacterTraining.LevelUp(Member, allowed, new CombatRolls(camp.Random), state.BaseItems, false);

        public IReadOnlyList<VerticalMenuRow> LearnableSpells()
        {
            var generated = SpellRules.GenerateSpellList(
                Member, SpellRules.ListMode.Learnable, state.Interface == InterfaceState.InCombat, state.BaseItems!, camp.currentScrollIndex);
            state.Current = generated.Character;
            if (generated.List is not { } list)
            {
                return [];
            }
            spellIds = [.. list.EntrySpellIds];
            return [.. list.Rows.Select(row => new VerticalMenuRow(row.Name, row.Heading))];
        }

        public void Learn(int entry)
        {
            if (spellIds[entry] is > 0 and var spell && Member.Spells is { } block)
            {
                var known = block.Known.ToArray();
                known[spell - 1] = 1;
                Member.Spells = block.With(_w => { _w.Known = known; });
            }
        }

        public void DrawSpellWindow(IndexedCanvas canvas)
        {
            frames.DrawTitleInset(canvas, state.MoonPhases);
            panel.DisplayCreatureName(canvas, Member, 1, 1, true, state.Interface);
        }

        public double MessageMilliseconds => state.TextDelay * 100;
    }
}
