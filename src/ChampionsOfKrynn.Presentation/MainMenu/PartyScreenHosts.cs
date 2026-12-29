using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Frames;
using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Presentation;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>The member training in CoK, for the shared <see cref="TrainingScreen"/>.</summary>
internal sealed class ChampionsTrainingHost(
    Character member,
    PartyRosterPanel panel,
    CharacterTrainingService training,
    byte trainingMask,
    IRandom random,
    double messageMilliseconds,
    ChampionsFrames frames,
    LevelUpSpellService spells,
    bool freeTraining) : ITrainingHost
{
    private byte trained;
    private IReadOnlyList<SpellId> learnable = [];

    public int NameLength => member.Identity.Name.Length;

    public double MessageMilliseconds => messageMilliseconds;

    public TrainingOffer Plan()
    {
        var prepared = training.Prepare(member, trainingMask, creationMode: false, freeTraining);
        var refusal = prepared.Kind switch
        {
            CharacterTrainingResultKind.Trained => TrainingRefusal.None,
            CharacterTrainingResultKind.Unconscious => TrainingRefusal.Unconscious,
            CharacterTrainingResultKind.ClassUnavailable => TrainingRefusal.ClassNotTrained,
            _ => TrainingRefusal.NotEnoughExperience,
        };
        if (refusal != TrainingRefusal.None)
        {
            return new(refusal, []);
        }
        trained = prepared.TrainedClassMask;
        return new(refusal,
        [
            .. CharacterTrainingService.TrainedClassIndexes(member, trained)
                .Select(index => $"{member.Progression.ClassLevels[index] + 1} {KrynnNames.Classes[index]}"),
        ]);
    }

    public void DrawName(IndexedCanvas canvas, int column, int row) =>
        panel.DisplayCreatureName(canvas, new PartyMemberView(member), column, row, false, InterfaceState.MainMenu);

    public bool LevelUp() =>
        training.Complete(member, trained, creationMode: false, random).SpellSelectionRequired;

    public IReadOnlyList<VerticalMenuRow> LearnableSpells()
    {
        var rows = new SpellMenuListBuilder(spells).Build(member, SpellMenuMode.Learn, inCombat: false).Rows ?? [];
        learnable = [.. rows.Where(row => !row.IsHeader).Select(row => row.Entry!.Spell)];
        return [.. rows.Select(SpellMenuMembers.From).Select(line => new VerticalMenuRow(line.Text, line.IsLabel))];
    }

    public void Learn(int entry) => spells.Learn(member, learnable[entry]);

    public void DrawSpellWindow(IndexedCanvas canvas)
    {
        frames.DrawTitleInset(canvas);
        panel.DisplayCreatureName(canvas, new PartyMemberView(member), 1, 1, true, InterfaceState.MainMenu);
    }
}

/// <summary>The knight petitioning in CoK, for the shared <see cref="KnightOrderScreen"/>.</summary>
internal sealed class ChampionsKnightOrderHost(Character member, KnightPromotionService promotion) : IKnightOrderHost
{
    public KnightPetition Petition => promotion.Eligibility(member);

    public string Name => member.Identity.Name;

    public int KnightOrder => member.Identity.KnightOrder;

    // The host's text grid draws the frame behind the canvas.
    public void DrawWindow(IndexedCanvas canvas) => CanvasText.ClearRect(canvas, 1, 1, 38, 22);

    public void Advance() => promotion.Advance(member);
}
