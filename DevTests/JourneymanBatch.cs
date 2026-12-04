using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The journeyman quest: offered by letter once the speciality is founded and the colony has fewer than three living masters
// (recruited ones count), makes a master without a visit or a new speciality, and never blocks the founding quest.
public sealed class JourneymanBatch : Batch
{
    private const string P = "makersmark.journeyman.";
    private const string Canary = P + "canary", Before = P + "no-offer-before-the-founding",
        Below = P + "an-offer-below-three-masters-and-none-at-three", Count = P + "recruited-masters-count-towards-three",
        Founding = P + "a-save-at-three-masters-still-gets-the-founding-quest", Complete = P + "completing-grants-the-trait-and-founds-nothing",
        Death = P + "a-masters-death-below-the-cap-offers-a-new-quest";

    public override string Id => "makersmark-journeyman";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the offer component exists and the cap is three"),
        new PlannedCase(Before, Levels.PlayerWorkflow, "with no speciality founded the colony is not offered a journeyman quest"),
        new PlannedCase(Below, Levels.PlayerWorkflow, "after the founding one letter is offered below three masters, a repeat adds none, the letter opens the dialog, and at three the letter is withdrawn"),
        new PlannedCase(Count, Levels.Mechanical, "a master who joined from elsewhere counts the same as one the quest made"),
        new PlannedCase(Founding, Levels.PlayerWorkflow, "with three masters a founding quest can still be started"),
        new PlannedCase(Complete, Levels.PlayerWorkflow, "the quest has no visit or picker, makes its candidate a master on completion, ends in success and founds no speciality"),
        new PlannedCase(Death, Levels.PlayerWorkflow, "when a master dies and the colony is below three again, a journeyman quest is offered"),
    };

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

    private static int Letters() => Find.LetterStack.LettersListForReading.Count(l => l is ChoiceLetter_JourneymanOffer);

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count)
    {
        var things = Enumerable.Range(0, count).Select(_ =>
        {
            var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
            return thing;
        }).ToList();
        Find.QuestManager.Notify_ThingsProduced(worker, things);
    }

    private static void MakeMaster(Pawn pawn) => QuestPart_GrantMastery.Grant(pawn);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var offer = JourneymanOffer.Current;
        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        var crafters = Enumerable.Range(0, 5).Select(i => Kit.Worker(ctx, new IntVec3(shop.minX + 1 + i * 2, 0, shop.minZ + 2), WorkTypeDefOf.Smithing, SkillDefOf.Crafting)).ToList();
        foreach (var w in crafters) w.skills.GetSkill(SkillDefOf.Crafting).Level = 6;

        {
            var c = ctx.Begin(Canary);
            c.Step(offer != null, "the offer component is on the game");
            c.Step(MasterCap.Max == 3, "the cap is three masters");
            if (offer == null) yield break;
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            offer.Review();
            c.Step(ColonyTraditions.Current.Speciality == null && !JourneymanOffer.ShouldOffer, "no speciality exists, so nothing should be offered");
            c.Step(Letters() == 0, "no journeyman letter was sent, not " + Letters());
            c.Conclude();
        }

        {
            var c = ctx.Begin(Below);
            var bonus = SpecialtyRoller.BonusesFor(category).First();
            ColonyTraditions.Current.Found(category, bonus);
            c.Step(MasterCap.Count() == 0 && JourneymanOffer.ShouldOffer, "the speciality is founded and there are no masters");
            offer.Review();
            c.Step(Letters() == 1, "one letter is offered, not " + Letters());
            offer.Review();
            c.Step(Letters() == 1, "a repeat check adds no second letter");
            Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_JourneymanOffer>().First().Open();
            c.Step(Find.WindowStack.IsOpen<Dialog_FoundingOffer>(), "the letter opens the category and candidate dialog");
            Find.WindowStack.TryRemove(typeof(Dialog_FoundingOffer));
            MakeMaster(crafters[0]);
            MakeMaster(crafters[1]);
            offer.Review();
            c.Step(MasterCap.Count() == 2 && Letters() == 1, "with two masters the offer stands");
            MakeMaster(crafters[2]);
            offer.Review();
            c.Step(MasterCap.Count() == 3 && !JourneymanOffer.ShouldOffer && Letters() == 0, "at three masters the offer is withdrawn");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Count);
            var recruit = crafters[3];
            recruit.skills.GetSkill(SkillDefOf.Crafting).Level = 6;
            c.Step(MasterCap.Count() == 3, "three masters before the recruit");
            MakeMaster(recruit);
            c.Step(MasterCap.Count() == 4, "a fourth master from elsewhere counts too, not " + MasterCap.Count());
            recruit.story.traits.RemoveTrait(recruit.story.traits.GetTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman));
            c.Conclude();
        }

        {
            var c = ctx.Begin(Founding);
            var candidate = crafters[3];
            var quest = ColonyQuestOffer.Current.StartFounding(candidate, category);
            c.Step(quest != null && quest.State == QuestState.Ongoing && PartOf<QuestPart_JudgeVisit>(quest) != null, "a founding quest with its visit starts at three masters");
            quest?.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Conclude();
        }

        {
            var c = ctx.Begin(Complete);
            var candidate = crafters[3];
            var colony = ColonyTraditions.Current;
            var speciality = colony.Speciality;
            int known = colony.Known.Count;
            // Room for the candidate: let one of the three go.
            var leaving = crafters[2];
            leaving.story.traits.RemoveTrait(leaving.story.traits.GetTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman));
            offer.Review();
            c.Step(Letters() == 1, "a letter is offered again with two masters");
            var quest = offer.Start(candidate, category);
            Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_JourneymanOffer>().ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));
            if (!Kit.Require(ctx, Complete, (quest != null && quest.State == QuestState.Ongoing, "the journeyman quest started"))) yield break;
            c.Step(quest.name.Contains(category.Label()) && quest.description.ToString().Contains(candidate.LabelShort), "the quest is named for the category and describes the candidate");
            c.Step(PartOf<QuestPart_JudgeVisit>(quest) == null && PartOf<QuestPart_ChooseSpeciality>(quest) == null, "it has no visit and no picker");
            c.Step(PartOf<QuestPart_Successor>(quest) != null, "it asks for a successor like the founding quest");
            offer.Review();
            c.Step(Letters() == 0, "no second offer while one quest runs");
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            Produce(candidate, item, QualityCategory.Excellent, 12);
            Produce(candidate, item, QualityCategory.Masterwork, 1);
            candidate.skills.GetSkill(SkillDefOf.Crafting).Level = 14;
            c.Step(!ColonyTraditions.IsColonyMaster(candidate), "the candidate is not a master before the goals complete");
            goals.Check();
            c.Step(goals.Signalled && ColonyTraditions.IsColonyMaster(candidate), "completing the goals makes the candidate a master at once");
            c.Step(quest.State == QuestState.EndedSuccess, "the quest ended in success");
            c.Step(colony.Speciality == speciality && colony.Known.Count == known, "no speciality was founded or changed");
            c.Step(!Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "no picker opened");
            c.Step(MasterCap.Count() == 3 && Letters() == 0, "the colony is at three masters and nothing is offered");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Death);
            offer.Review();
            c.Step(Letters() == 0, "no offer at three masters");
            crafters[0].Kill(null);
            c.Step(MasterCap.Count() == 2, "a master died, leaving two");
            offer.Review();
            c.Step(Letters() == 1, "a new journeyman quest is offered, not " + Letters());
            c.Conclude();
        }
    }
}
