using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>Modify Character (OVL16.PAS:949), on the shared <see cref="CharacterModifyScreen"/>.</summary>
// DECIDED (user, 2026-12-27): the shared screens with DKK's words. OVL16.PAS:949-1180 changes a value with Left and Right
// under "Keep Exit", and cannot rename.
public sealed partial class PoolOfRadianceFrontEnd
{
    private CharacterModifyScreen? modify;

    private sealed class ModifyHost(PoolOfRadianceFrontEnd end) : ICharacterModifyHost
    {
        private PoolModifySnapshot? saved;
        private string name = end.party[end.current].Name;

        private PoolCharacter Member => end.party[end.current];

        private CharacterSheetContents Contents => PoolOfRadianceSheet.Contents(Member, end.baseItems);

        public bool CanModify => PoolModification.IsModifiable(Member);

        public string Name => Member.Name;

        public double MessageMilliseconds => end.TextDelay * 100;

        // Held until Keep: a half-typed name need not be one a character can have.
        public void SetName(string changed) => name = changed;

        public void DrawSheet(IndexedCanvas canvas)
        {
            saved = PoolModification.Snapshot(Member);
            end.DrawSheet(canvas);
        }

        public void PrintStat(IndexedCanvas canvas, int stat, bool active) =>
            end.sheet.PrintStat(canvas, Contents, stat, active);

        public void PrintHitPoints(IndexedCanvas canvas, bool active) =>
            end.roster.PrintHitPoints(canvas, Member, 31, 3, active, false);

        public void PrintCombatStats(IndexedCanvas canvas) => end.sheet.PrintCombatStats(canvas, Contents);

        public void Adjust(int field, bool increase) => PoolModification.Adjust(Member, field, increase);

        public void Restore() => PoolModification.Restore(Member, saved!);

        public bool Keep()
        {
            if (CharacterFileStem.Create(name).Length == 0)
            {
                return false;
            }
            Member.Name = name;
            PoolModification.Finish(Member);
            return true;
        }
    }
}
