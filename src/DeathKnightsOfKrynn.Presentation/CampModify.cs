using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:ModifyCharacterMenu (895-1198): the party menu's Modify Character, on the shared <see cref="CharacterModifyScreen"/>.</summary>
public sealed partial class CampMenu
{
    private IEnumerable<bool> ModifyCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is null)
        {
            yield break;
        }
        if (BeginModal(new CharacterModifyScreen(text, state.Interface, new ModifyHost(this, state, panel)), canvas))
        {
            yield return true;
        }
    }

    private sealed class ModifyHost(CampMenu camp, ICampState state, PartyPanel panel) : ICharacterModifyHost
    {
        private ModifySnapshot? saved;

        private DeathKnightsCharacter Member => state.Current!;

        public bool CanModify => CharacterModification.IsModifiable(Member);

        public string Name => Member.Identity.Name;

        public double MessageMilliseconds => state.TextDelay * 100;

        public void SetName(string name) => Member.Identity.Name = name;

        public void DrawSheet(IndexedCanvas canvas)
        {
            camp.DisplayChar(canvas);
            saved = CharacterModification.Snapshot(Member);
        }

        public void PrintStat(IndexedCanvas canvas, int stat, bool active) => camp.PrintStat(canvas, stat, active);

        public void PrintHitPoints(IndexedCanvas canvas, bool active) =>
            panel.PrintHitPoints(canvas, Member, 31, 3, active, false);

        public void PrintCombatStats(IndexedCanvas canvas) => camp.PrintCombatStats(canvas);

        public void Adjust(int field, bool increase)
        {
            if (increase)
            {
                CharacterModification.Add(Member, field);
            }
            else
            {
                CharacterModification.Subtract(Member, field);
            }
        }

        public void Restore() => CharacterModification.Restore(Member, saved!);

        public bool Keep()
        {
            CharacterModification.Finish(Member);
            return true;
        }
    }
}
