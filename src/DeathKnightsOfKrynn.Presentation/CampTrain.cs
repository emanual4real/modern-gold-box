using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:TrainingMenu (1646-1816): the party menu's Train Character, one level at a time for the classes the trainer teaches.</summary>
// PORT DEFECT: chargen.pas:1673-1675, 1732 and 1736 print their message in yellow and wait; the port uses the bottom line's own colour.
// SOURCE DEFECT: gdconsts.pas:575 declares notEnoughExperienceText as String[20] and gives it 21 characters, so it reads "not enough experienc".
public sealed partial class CampMenu
{
    public const string ConsciousTrainingMessage = "we only train conscious people";
    public const string ClassTrainingMessage = "we don't train that class here";
    public const string NotEnoughExperience = "not enough experienc";
    public const string WillBecome = " will become:";
    public const string ALevel = "    a level ";
    public const string AndALevel = "and a level ";
    public const string WishToTrainQuery = "do you wish to train? ";
    public const string Congratulations = "congratulations...";

    private IEnumerable<bool> TrainCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is not { } member)
        {
            yield break;
        }
        var plan = CharacterTraining.Plan(member, state.TrainMask);
        if (!ReferenceEquals(plan.Character, member))
        {
            state.Current = plan.Character;
        }
        if (plan.Outcome != TrainingOutcome.Ready)
        {
            BeginBottomLine(canvas, plan.Outcome switch
            {
                TrainingOutcome.Unconscious => ConsciousTrainingMessage,
                TrainingOutcome.ClassNotTrained => ClassTrainingMessage,
                _ => NotEnoughExperience,
            });
            yield return true;
            yield break;
        }

        DkkFrames.ClearBox(canvas, 1, 1, 38, 22);
        var trained = state.Current!;
        panel.DisplayCreatureName(canvas, trained, 4, 4, false, state.Interface);
        text.DisplayString(canvas, trained.Identity.Name.Length + 4, 4, LightGreen, 0, WillBecome);
        var row = 4;
        foreach (var (classId, level) in CharacterTraining.Becoming(trained, plan.Allowed))
        {
            row++;
            text.DisplayString(canvas, 6, row, LightGreen, 0, (row == 5 ? ALevel : AndALevel) + level + " " + CharacterCreation.ClassNames[classId]);
        }
        menu.OpenYesNo(canvas, WishToTrainQuery, 0);
        mode = Mode.Question;
        yield return true;
        if (!questionYes)
        {
            yield break;
        }
        BeginBottomLine(canvas, Congratulations);
        yield return true;

        var raised = CharacterTraining.LevelUp(trained, plan.Allowed, new CombatRolls(Random), state.BaseItems, false);
        state.Current = raised;
        if (CharacterTraining.ChoosesASpell(trained, raised))
        {
            // chargen.pas:1766-1778: the spells to choose from, until one is picked or there are none.
            spellIndex = -1;
            do
            {
                if (BeginSpellMenu(canvas, SpellRules.ListMode.Learnable, 4))
                {
                    yield return true;
                }
            }
            while (pickedSpell == 0 && listNotEmpty);
            if (pickedSpell > 0 && state.Current!.Spells is { } block)
            {
                var known = block.Known.ToArray();
                known[pickedSpell - 1] = 1;
                state.Current = state.Current with { Spells = block with { Known = known } };
            }
            spellIndex = -1;
        }
    }
}
