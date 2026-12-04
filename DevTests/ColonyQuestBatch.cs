using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The founding quest: offered once by letter, tracks three goals for a named candidate, grants the master trait, opens the
// trait picker and founds the colony speciality; declining resets it. Quest progress and a pending founding survive reloads.
public sealed class ColonyQuestBatch : Batch
{
    private const string P = "makersmark.colonyquest.";
    private const string Canary = P + "canary", Offer = P + "a-new-game-offers-the-founding-quest-once",
        Counting = P + "only-the-candidates-excellent-items-in-the-category-count", AnyOrder = P + "goals-tick-off-in-any-order-and-completion-opens-the-picker",
        Reopen = P + "a-closed-picker-stays-pending-and-reopens", Decline = P + "declining-resets-everything-and-offers-a-new-quest",
        Partway = P + "progress-is-recorded", Before = P + "before-first-save",
        Progress = P + "reload-keeps-quest-progress", AddedMod = P + "a-save-the-mod-is-added-to-gets-one-offer", Pending = P + "reload-keeps-the-pending-founding",
        Choose = P + "picking-a-trait-founds-the-speciality";

    public override string Id => "makersmark-colonyquest";
    public override int SegmentCount => 3;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the offer component exists and a category and a candidate can be named"),
        new PlannedCase(Offer, Levels.PlayerWorkflow, "a new game has exactly one founding letter, a second offer attempt adds none, and the letter opens the category and candidate dialog"),
        new PlannedCase(Counting, Levels.Mechanical, "the candidate's Excellent items in the category count; another colonist's, a Good one, another category's and ones from before the quest do not"),
        new PlannedCase(AnyOrder, Levels.PlayerWorkflow, "items, then the masterpiece, then Crafting 14 complete the goals; completion grants the trait and opens the picker"),
        new PlannedCase(Reopen, Levels.PlayerWorkflow, "closing the picker keeps the founding pending and the quest button's action reopens it"),
        new PlannedCase(Decline, Levels.PlayerWorkflow, "declining fails the quest, takes the trait back, offers a new quest, and the new quest starts with every goal reset (skill first, items last also completes)"),
        new PlannedCase(Partway, Levels.Mechanical, "a quest with seven of twelve items is recorded"),
        new PlannedCase(Before, Levels.Mechanical, "the offer component and letters are prepared as a save from before the mod would be"),
        new PlannedCase(Progress, Levels.Mechanical, "after a reload the quest's count, candidate and skill goal are as before, and the rest of the goals complete it into a pending founding"),
        new PlannedCase(AddedMod, Levels.Mechanical, "a save without the offer component gets exactly one offer on load, and a plain reload adds none"),
        new PlannedCase(Pending, Levels.Mechanical, "after another reload the founding is still pending and can be reopened"),
        new PlannedCase(Choose, Levels.PlayerWorkflow, "picking a trait founds the colony speciality with its size in range, completes the quest and keeps the master trait"),
    };

    private static Quest FoundingQuest() =>
        Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing);

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

    // The judge stays out the visit and leaves, which completes the visit stage.
    private static void FinishVisit(Quest quest)
    {
        var visit = PartOf<QuestPart_JudgeVisit>(quest);
        visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
        visit.judge?.ExitMap(false, Rot4.North);
        visit.Review();
    }

    private static int FoundingLetters() => Find.LetterStack.LettersListForReading.Count(l => l is ChoiceLetter_FoundingOffer);

    private static Thing Craft(ThingDef def, QualityCategory quality)
    {
        var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
        return thing;
    }

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count)
    {
        var things = Enumerable.Range(0, count).Select(_ => Craft(def, quality)).ToList();
        Find.QuestManager.Notify_ThingsProduced(worker, things);
    }

    private static Pawn Colonist(string id) => Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber.ToString() == id);

    private static void SetCrafting(Pawn pawn, int level) => pawn.skills.GetSkill(SkillDefOf.Crafting).Level = level;

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var offerComponent = ColonyQuestOffer.Current;

        if (index == 1)
        {
            var c = ctx.Begin(Progress);
            var quest = FoundingQuest();
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            if (!Kit.Require(ctx, Progress, (goals != null, "the founding quest survived the reload"))) yield break;
            var candidate = Colonist(ctx.Recall("candidate"));
            var def = GearClassifier.DefsIn(goals.category).First(d => d.HasComp(typeof(CompQuality)));
            c.Observe("items", goals.items).Observe("skill", goals.candidate?.skills.GetSkill(SkillDefOf.Crafting).Level);
            c.Step(candidate != null && goals.candidate == candidate, "the candidate is the same colonist");
            c.Step(goals.items == 7 && goals.SkillMet && !goals.masterpiece, "seven items, the skill met and no masterpiece, as saved");
            c.Step(goals.DescriptionPart.Contains(goals.category.Label() + ": 7/12"), "the quest shows '" + goals.category.Label() + ": 7/12'");
            Produce(candidate, def, QualityCategory.Excellent, 5);
            c.Step(goals.ItemsMet && !goals.Signalled, "twelve items are met but the masterpiece is not");
            Produce(candidate, def, QualityCategory.Masterwork, 1);
            c.Step(goals.Signalled, "the masterpiece completes the goals");
            FinishVisit(quest);
            var choose = PartOf<QuestPart_ChooseSpeciality>(quest);
            c.Step(choose.Pending && ColonyTraditions.IsColonyMaster(candidate), "the founding is pending and the candidate is a master");
            c.Step(Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the trait picker opened");
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            c.Conclude();

            var d = ctx.Begin(AddedMod);
            d.Step(offerComponent != null && offerComponent.Offered, "the offer component came back after the reload and recorded the offer");
            d.Step(FoundingLetters() == 1, "exactly one founding letter after loading a save with no component, not " + FoundingLetters());
            d.Conclude();
            ctx.Remember("candidate", candidate.thingIDNumber.ToString());
            yield return Wait.Reload();
            yield break;
        }

        if (index == 2)
        {
            var c = ctx.Begin(Pending);
            var quest = FoundingQuest();
            var choose = PartOf<QuestPart_ChooseSpeciality>(quest);
            if (!Kit.Require(ctx, Pending, (choose != null, "the founding quest survived the reload"))) yield break;
            c.Step(choose.Pending, "the founding is still pending");
            c.Step(FoundingLetters() == 1, "the offer did not repeat on a plain reload");
            c.Step(offerComponent.Offered, "the component still records the offer");
            choose.QuestActionInvoke();
            c.Step(Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the picker reopens from the quest");
            c.Conclude();

            var d = ctx.Begin(Choose);
            var bonus = SpecialtyRoller.BonusesFor(choose.category).First();
            var tradition = choose.Choose(bonus);
            var candidate = Colonist(ctx.Recall("candidate"));
            d.Observe("speciality", tradition?.Describe());
            d.Step(tradition != null && tradition.percent >= bonus.minPercent && tradition.percent <= bonus.maxPercent, "the speciality was founded within the trait's range");
            d.Step(ColonyTraditions.Current.Speciality == tradition && tradition.category == choose.category, "it is the colony's current speciality in the quest's category");
            d.Step(quest.State == QuestState.EndedSuccess, "the quest ended in success");
            d.Step(!choose.Pending && ColonyTraditions.IsColonyMaster(candidate), "nothing is pending and the candidate is still a master");
            d.Step(!choose.QuestActionAvailable, "the quest button is gone");
            d.Conclude();
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            yield break;
        }

        var map = ctx.Map;
        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var other = categories.First(k => k != category && GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var otherItem = GearClassifier.DefsIn(other).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        var candidate0 = Kit.Worker(ctx, new IntVec3(shop.minX + 2, 0, shop.minZ + 2), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        var helper = Kit.Worker(ctx, new IntVec3(shop.minX + 5, 0, shop.minZ + 2), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        var master = Kit.Worker(ctx, new IntVec3(shop.minX + 5, 0, shop.minZ + 5), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        master.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
        SetCrafting(candidate0, 6);
        SetCrafting(helper, 6);

        {
            var c = ctx.Begin(Canary);
            c.Step(offerComponent != null, "the offer component is on the game");
            if (offerComponent == null) yield break;
            c.Step(categories.Count > 1, "there are categories to pick");
            c.Step(MasteryRules.IsEligibleCandidate(candidate0) && !MasteryRules.IsEligibleCandidate(master), "a colonist can be named, a master cannot");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Offer);
            c.Step(offerComponent.Offered, "the offer was recorded at the start of the game");
            c.Step(FoundingLetters() == 1, "there is exactly one founding letter, not " + FoundingLetters());
            offerComponent.LoadedGame();
            c.Step(FoundingLetters() == 1, "loading again adds no second offer");
            var letter = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_FoundingOffer>().First();
            letter.Open();
            c.Step(Find.WindowStack.IsOpen<Dialog_FoundingOffer>(), "the letter opens the category and candidate dialog");
            Find.WindowStack.TryRemove(typeof(Dialog_FoundingOffer));
            c.Conclude();
        }

        Quest quest0;
        QuestPart_CraftingGoals goals0;
        {
            var c = ctx.Begin(Counting);
            Produce(candidate0, item, QualityCategory.Excellent, 3);
            quest0 = offerComponent.StartFounding(candidate0, category);
            goals0 = PartOf<QuestPart_CraftingGoals>(quest0);
            if (!Kit.Require(ctx, Counting, (goals0 != null && quest0.State == QuestState.Ongoing, "the founding quest started and is ongoing"))) yield break;
            c.Observe("quest name", quest0.name);
            c.Step(string.Equals(quest0.name, "Make a name in " + category.Label(), System.StringComparison.OrdinalIgnoreCase) && quest0.description.ToString().Contains(candidate0.LabelShort), "the quest is named for the category and its description names the candidate");
            c.Step(goals0.items == 0, "three Excellent items made before the quest do not count");
            Produce(helper, item, QualityCategory.Excellent, 2);
            Produce(candidate0, item, QualityCategory.Good, 2);
            Produce(candidate0, otherItem, QualityCategory.Excellent, 2);
            c.Step(goals0.items == 0, "another colonist's items, Good ones and another category's do not count");
            Produce(candidate0, item, QualityCategory.Excellent, 2);
            c.Step(goals0.items == 2, "two Excellent items by the candidate in the category count, not " + goals0.items);
            c.Step(!goals0.masterpiece, "an Excellent item is not a masterpiece");
            c.Conclude();
        }

        {
            var c = ctx.Begin(AnyOrder);
            Produce(candidate0, item, QualityCategory.Excellent, 10);
            c.Step(goals0.ItemsMet && !goals0.SkillMet && !goals0.masterpiece && !goals0.Signalled, "twelve items alone do not complete the goals; the skill is " + candidate0.skills.GetSkill(SkillDefOf.Crafting).Level);
            Produce(candidate0, item, QualityCategory.Legendary, 1);
            c.Step(goals0.masterpiece && !goals0.Signalled, "a Legendary ticks the masterpiece, the skill is still short");
            c.Step(!ColonyTraditions.IsColonyMaster(candidate0), "the candidate is not a master yet");
            SetCrafting(candidate0, 14);
            goals0.Check();
            c.Step(goals0.Signalled, "Crafting 14 completes the goals");
            c.Step(!ColonyTraditions.IsColonyMaster(candidate0), "the candidate waits for the judge");
            FinishVisit(quest0);
            var choose0 = PartOf<QuestPart_ChooseSpeciality>(quest0);
            c.Step(ColonyTraditions.IsColonyMaster(candidate0), "the candidate became a master craftsman");
            c.Step(choose0.Pending && Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the founding is pending and the picker is open");
            c.Step(ColonyTraditions.Current.Speciality == null, "no speciality is founded before the pick");
            c.Conclude();
        }

        var pick0 = PartOf<QuestPart_ChooseSpeciality>(quest0);
        {
            var c = ctx.Begin(Reopen);
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            c.Step(!Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>() && pick0.Pending && pick0.QuestActionAvailable, "with the picker closed the founding is pending and the quest offers its button");
            pick0.QuestActionInvoke();
            c.Step(Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the button's action reopens the picker");
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            c.Conclude();
        }

        Quest quest1;
        {
            var c = ctx.Begin(Decline);
            int letters = FoundingLetters();
            pick0.Decline();
            c.Step(quest0.State == QuestState.EndedFailed, "the declined quest failed");
            c.Step(!ColonyTraditions.IsColonyMaster(candidate0), "the master trait given by the quest was taken back");
            c.Step(ColonyTraditions.Current.Speciality == null, "no speciality was founded");
            c.Step(FoundingLetters() == letters + 1, "a new founding offer was sent");
            c.Step(FoundingQuest() == null, "no founding quest is running until the player picks again");
            // The skill is met again at once; items come last this time.
            quest1 = offerComponent.StartFounding(candidate0, category);
            var goals1 = PartOf<QuestPart_CraftingGoals>(quest1);
            c.Step(goals1.items == 0 && !goals1.masterpiece && goals1.SkillMet && !goals1.Signalled, "the new quest starts with no items and no masterpiece, and Crafting 14 already met");
            Produce(candidate0, item, QualityCategory.Masterwork, 1);
            c.Step(goals1.masterpiece && !goals1.Signalled, "the masterpiece first");
            Produce(candidate0, item, QualityCategory.Excellent, 11);
            FinishVisit(quest1);
            c.Step(goals1.Signalled && PartOf<QuestPart_ChooseSpeciality>(quest1).Pending, "the twelfth item last completes the goals in a different order");
            // Close it again and make a fresh quest for the save: decline once more to start from nothing.
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            PartOf<QuestPart_ChooseSpeciality>(quest1).Decline();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Partway);
            var quest = offerComponent.StartFounding(candidate0, category);
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            Produce(candidate0, item, QualityCategory.Excellent, 7);
            c.Step(goals.items == 7 && goals.SkillMet && !goals.masterpiece, "seven items and the skill, no masterpiece");
            ctx.Remember("candidate", candidate0.thingIDNumber.ToString());
            c.Conclude();
        }

        {
            // A save from before the mod has no offer component and no founding letter.
            var c = ctx.Begin(Before);
            foreach (var letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_FoundingOffer>().ToList()) Find.LetterStack.RemoveLetter(letter);
            Verse.Current.Game.components.Remove(offerComponent);
            c.Step(ColonyQuestOffer.Current == null && FoundingLetters() == 0, "the component and the letters are gone, as in a save the mod was not in");
            c.Conclude();
        }
        yield return Wait.Reload();
    }
}
