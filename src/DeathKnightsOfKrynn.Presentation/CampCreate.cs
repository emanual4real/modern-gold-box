using Krynn.Core.Characters;
using Krynn.Presentation;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:CreateCharacterMenu (259-869): the party menu's Create New Character, on the shared <see cref="CharacterCreationScreen"/>.</summary>
public sealed partial class CampMenu
{
    private IEnumerable<bool> CreateCharacterFlow(IndexedCanvas canvas)
    {
        var host = new CreationHost(this, CharacterCreation.Blank(Random), state, frames, graphics);
        if (BeginModal(new CharacterCreationScreen(text, state.Interface, host), canvas))
        {
            yield return true;
        }
    }

    private sealed class CreationHost(CampMenu camp, DeathKnightsCharacter made, ICampState state, DkkFrames frames, DkkGraphics graphics) : ICharacterCreationHost
    {
        private byte deityAlignments = 0xFF;
        private IReadOnlyList<byte> classes = [];
        private IReadOnlyList<byte> deities = [];
        private IReadOnlyList<byte> alignments = [];
        private bool itemsGiven;

        public string Name => made.Identity.Name;

        public IIconEditorArt IconArt => graphics.IconArt;

        public CreationList? List(int step) => KrynnCreationLists.At(step, Choices);

        private IReadOnlyList<string> Choices(KrynnCreationChoice choice)
        {
            switch (choice)
            {
                case KrynnCreationChoice.Race:
                    return CharacterCreation.RaceNames.Take(7).ToArray();
                case KrynnCreationChoice.Gender:
                    return CharacterCreation.GenderNames;
                case KrynnCreationChoice.Class:
                    classes = [.. CharacterCreation.ClassesOf(made.Identity.Race)];
                    return [.. classes.Select(id => CharacterCreation.ClassNames[id])];
                case KrynnCreationChoice.Deity:
                    deities = CharacterCreation.NeedsDeity(made) ? [.. CharacterCreation.DeitiesOf(made)] : [];
                    return [.. deities.Select(id => CharacterCreation.DeityNames[id])];
                default:
                    alignments = [.. CharacterCreation.AlignmentsOf(made, deityAlignments)];
                    return [.. alignments.Select(id => CharacterCreation.AlignmentNames[id])];
            }
        }

        public void Choose(int step, int index)
        {
            switch ((KrynnCreationChoice)step)
            {
                case KrynnCreationChoice.Race:
                    CharacterCreation.SetRace(made, (Race)index);
                    break;
                case KrynnCreationChoice.Gender:
                    made.Identity.Gender = (sbyte)index;
                    break;
                case KrynnCreationChoice.Class:
                    CharacterCreation.SetClass(made, classes[index]);
                    if (!CharacterCreation.NeedsDeity(made))
                    {
                        deityAlignments = CharacterCreation.SetDeity(made, 0);
                    }
                    break;
                case KrynnCreationChoice.Deity:
                    deityAlignments = CharacterCreation.SetDeity(made, deities[index]);
                    break;
                default:
                    CharacterCreation.SetAge(CharacterCreation.SetAlignment(made, alignments[index]), camp.Random);
                    break;
            }
        }

        // chargen.pas draws the lists over what the party menu left on screen.
        public void DrawListWindow(IndexedCanvas canvas)
        {
        }

        public void Roll() => CharacterCreation.RollAbilities(made, camp.Random, state.BaseItems);

        public void DrawSheet(IndexedCanvas canvas)
        {
            camp.sheet = made;
            camp.DisplayChar(canvas);
        }

        public bool Rename(string name)
        {
            made.Identity.Name = name;
            return true;
        }

        public void DrawIconWindow(IndexedCanvas canvas) =>
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);

        public IconLook DefaultIcon()
        {
            CharGenRules.SetDefaultIcon(made);
            var appearance = made.Appearance;
            return new IconLook(appearance.IconHead, appearance.IconBody, appearance.IconSize, appearance.IconColors);
        }

        public void SetIcon(IconLook look) => Apply(made.Appearance, look);

        public string? SaveFailure => state.Roster?.SaveFailure;

        public string? Save(bool overwrite)
        {
            if (!itemsGiven && state.BaseItems is { } table)
            {
                CharGenRules.CreateStartingItems(made, kind => state.ItemTemplate(kind), table, state.PartyMoveModifier);
                itemsGiven = true;
            }
            return state.Roster?.Save(made, overwrite);
        }
    }

    private static void Apply(Appearance appearance, IconLook look)
    {
        appearance.IconHead = look.Head;
        appearance.IconBody = look.Body;
        appearance.IconSize = look.Size;
        appearance.IconColors = look.Colors;
    }
}
