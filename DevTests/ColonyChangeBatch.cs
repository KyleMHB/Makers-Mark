using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The change quest: a colony master, no sooner than a year after the founding or last change, builds a body of work and a
// masterpiece, a judge visits and the colony founds a new version. The old speciality stays usable at two thirds of its size,
// once; gear made keeps its tag's size; failing or declining keeps the current speciality; with no master left the quest pauses.
public sealed class ColonyChangeBatch : Batch
{
    private const string P = "makersmark.colonychange.";
    private const string Canary = P + "canary", Cooldown = P + "it-cannot-start-within-a-year-of-the-founding-or-last-change",
        Complete = P + "completing-it-founds-a-new-version-and-keeps-the-old-at-two-thirds",
        Gear = P + "gear-keeps-its-size-and-an-item-holds-old-and-new-tags", Names = P + "former-and-current-read-differently-to-the-player",
        Decline = P + "declining-keeps-the-current-speciality", Fail = P + "a-failed-quest-keeps-the-current-speciality",
        Once = P + "a-later-change-does-not-reduce-an-older-former-speciality-again", Paused = P + "with-no-master-left-the-quest-pauses-and-resumes",
        Before = P + "before-reload", After = P + "reload-keeps-former-specialities-the-cooldown-and-the-quest";

    public override string Id => "makersmark-colonychange";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the change quest exists, and a colony without a speciality cannot start one"),
        new PlannedCase(Cooldown, Levels.PlayerWorkflow, "right after a founding the quest cannot start and says how long is left; after a year it starts for a colony master and not for anyone else"),
        new PlannedCase(Complete, Levels.PlayerWorkflow, "twelve items and a masterpiece from a master with low Crafting, a judge's visit and a pick found version 2, make no new master and cut version 1 to two thirds, rounded down"),
        new PlannedCase(Gear, Levels.Mechanical, "an item made before the change keeps its tag's size, and one item can hold the old and the new tag in one category"),
        new PlannedCase(Names, Levels.Mechanical, "the former version shows as former in the tag and the lists, and the current one does not"),
        new PlannedCase(Decline, Levels.PlayerWorkflow, "declining at the pick fails the quest, keeps the current version at its size and starts no founding quest"),
        new PlannedCase(Fail, Levels.PlayerWorkflow, "a change quest ended as failed leaves the current speciality alone"),
        new PlannedCase(Once, Levels.Mechanical, "a third version cuts version 2 but leaves version 1 as it was"),
        new PlannedCase(Paused, Levels.PlayerWorkflow, "a lost candidate with no master left pauses the quest without a dialog; a new master makes it ask for a successor"),
        new PlannedCase(Before, Levels.Mechanical, "the versions, the cooldown and a change quest in progress are recorded"),
        new PlannedCase(After, Levels.Mechanical, "after a reload the former version is still cut, the cooldown is as before and the quest keeps its progress"),
    };

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count)
    {
        var things = Enumerable.Range(0, count).Select(_ =>
        {
            var thing = Make(def);
            thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
            return thing;
        }).ToList();
        Find.QuestManager.Notify_ThingsProduced(worker, things);
    }

    private static void FinishVisit(Quest quest)
    {
        var visit = PartOf<QuestPart_JudgeVisit>(quest);
        visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
        visit.judge?.ExitMap(false, Rot4.North);
        visit.Review();
    }

    private static void ClosePicker() => Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));

    // Moves the last founding a year back, so the change quest can start.
    private static void AgeCooldown() => ColonyTraditions.Current.lastFoundedTick = Find.TickManager.TicksGame - ColonyChange.CooldownTicks;

    private static string Fingerprint(ColonyTraditions colony) =>
        string.Join(";", colony.Known.Where(t => t.IsColony).Select(t => t.category + "/" + t.bonusDefName + "/" + t.percent + "/v" + t.version + "/" + t.reduced));

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);

        if (index == 1)
        {
            var c = ctx.Begin(After);
            var colony = ColonyTraditions.Current;
            if (!Kit.Require(ctx, After, (colony != null, "the colony traditions component is on the loaded world"))) yield break;
            c.Observe("before", ctx.Recall("fp")).Observe("after", Fingerprint(colony));
            c.Step(Fingerprint(colony) == ctx.Recall("fp"), "the versions, their sizes and which are cut are as before the save");
            c.Step(colony.Known.Where(t => t.IsColony).Single(t => t.version == 1).reduced, "version 1 is still cut and is not cut again");
            c.Step(ColonyChange.AvailableAtTick.ToString() == ctx.Recall("available"), "the cooldown ends at the same tick as before the save");
            var quest = ColonyChange.Active;
            c.Step(quest != null, "the change quest survived the reload");
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            c.Step(goals != null && goals.items == 5 && !goals.requireSkill, "it still has its 5 items and needs no Crafting level");
            c.Step(PartOf<QuestPart_ChooseSpeciality>(quest)?.change == true && PartOf<QuestPart_Successor>(quest)?.rule == SuccessorRule.ColonyMaster, "it is still a change quest that asks for a colony master as successor");
            c.Step(ColonyChange.WhyNot() == "A change quest is already running.", "a second one cannot start while it runs");
            c.Conclude();
            yield break;
        }

        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var other = categories.First(k => k != category && GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var bonuses = SpecialtyRoller.BonusesFor(category).ToList();
        var shop = Kit.Area(ctx, 9, 8);
        var workers = Enumerable.Range(0, 8).Select(i => Kit.Worker(ctx, new IntVec3(shop.minX + 1 + i % 4 * 2, 0, shop.minZ + 1 + i / 4 * 3), WorkTypeDefOf.Smithing, SkillDefOf.Crafting)).ToList();
        foreach (var w in workers) w.skills.GetSkill(SkillDefOf.Crafting).Level = 4;
        var colonyNow = ColonyTraditions.Current;

        {
            var c = ctx.Begin(Canary);
            c.Step(MakersMarkChangeQuestDefOf.MakersMark_Change != null && ColonyChange.WhyNot() == "The colony has no speciality to change yet.", "the quest def exists and a colony with no speciality cannot start it");
            c.Step(ColonyChange.Start(workers[0], category) == null, "nothing starts");
            c.Conclude();
        }

        var v1 = colonyNow.Found(category, bonuses[0]);
        v1.percent = 14;
        var master = workers[0];
        QuestPart_GrantMastery.Grant(master);
        Thing old = Make(item);
        old.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
        CompMakerTags.Of(old).Add(v1);

        {
            var c = ctx.Begin(Cooldown);
            c.Step(colonyNow.lastFoundedTick == Find.TickManager.TicksGame, "the founding recorded its tick");
            var why = ColonyChange.WhyNot();
            c.Observe("reason", why);
            c.Step(why != null && why.StartsWith("The colony can change its speciality no sooner than a year"), "right after the founding the quest cannot start and says why");
            c.Step(ColonyChange.Start(master, category) == null && ColonyChange.Active == null, "starting it does nothing");
            colonyNow.lastFoundedTick = Find.TickManager.TicksGame - ColonyChange.CooldownTicks + 60000;
            c.Step(ColonyChange.WhyNot() != null, "a day short of a year it still cannot start");
            AgeCooldown();
            c.Step(ColonyChange.WhyNot() == null, "after a year it can");
            c.Step(ColonyChange.Start(workers[1], category) == null, "a colonist who is not a master cannot be named");
            ColonyChange.OpenOffer();
            c.Step(Find.WindowStack.IsOpen<Dialog_FoundingOffer>(), "the offer dialog opens");
            Find.WindowStack.TryRemove(typeof(Dialog_FoundingOffer));
            c.Conclude();
        }

        Tradition v2 = null;
        {
            var c = ctx.Begin(Complete);
            var quest = ColonyChange.Start(master, category);
            if (!Kit.Require(ctx, Complete, (quest != null, "the change quest started"))) yield break;
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            c.Step(!goals.requireSkill && goals.SkillMet && master.skills.GetSkill(SkillDefOf.Crafting).Level < MasteryRules.CraftingNeeded, "the master's low Crafting is no goal");
            c.Step(PartOf<QuestPart_GrantMastery>(quest) == null && PartOf<QuestPart_Successor>(quest).rule == SuccessorRule.ColonyMaster, "the quest grants no mastery and asks a master as successor");
            Produce(master, item, QualityCategory.Excellent, 11);
            c.Step(!goals.Signalled && PartOf<QuestPart_JudgeVisit>(quest).state == JudgeVisitState.Idle, "eleven items and no masterpiece wait");
            Produce(master, item, QualityCategory.Masterwork, 1);
            c.Step(goals.Signalled && PartOf<QuestPart_JudgeVisit>(quest).state == JudgeVisitState.Visiting, "twelve items and a masterpiece bring the judge");
            c.Step(!Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "no picker while the judge is here");
            int masters = workers.Count(ColonyTraditions.IsColonyMaster);
            FinishVisit(quest);
            var choose = PartOf<QuestPart_ChooseSpeciality>(quest);
            c.Step(choose.Pending && Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the judge leaving opens the picker");
            ClosePicker();
            v2 = choose.Choose(bonuses[bonuses.Count > 1 ? 1 : 0]);
            c.Step(v2 != null && v2.version == 2 && colonyNow.Speciality == v2 && v2.category == category, "version 2 is founded in the same category and is current");
            c.Step(v1.percent == 9 && v1.reduced && !v2.reduced, "version 1 is cut from 14 to 9 and version 2 is not cut");
            c.Step(colonyNow.Knows(v1) && colonyNow.Known.Count(t => t.IsColony) == 2, "both are known");
            c.Step(quest.State == QuestState.EndedSuccess && workers.Count(ColonyTraditions.IsColonyMaster) == masters, "the quest succeeded and made no master");
            c.Step(colonyNow.lastFoundedTick == Find.TickManager.TicksGame && ColonyChange.WhyNot() != null, "the cooldown started again");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Gear);
            var tags = CompMakerTags.Of(old);
            c.Step(tags.Tags.Count == 1 && tags.Tags[0].percent == 14 && tags.Tags[0].version == 1, "the item made before keeps its tag at 14%, not 9%");
            c.Step(tags.Add(v2) && tags.Has(v1) && tags.Has(v2) && tags.Tags.Count == 2, "it takes the new version's tag as well");
            c.Step(tags.Tags.Select(t => t.percent).OrderBy(p => p).SequenceEqual(new[] { v2.percent, 14 }.OrderBy(p => p)), "each tag shows the size it had");
            var made = Make(item);
            made.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Excellent, ArtGenerationContext.Colony);
            var fresh = CompMakerTags.Of(made);
            c.Step(colonyNow.KnownFor(item).Any(t => t.version == 1 && t.percent == 9) && colonyNow.KnownFor(item).Any(t => t.version == 2), "a master now offers both versions for new gear, the old at 9%");
            c.Step(fresh != null, "a fresh item takes tags");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Names);
            var name = Faction.OfPlayer.Name;
            c.Observe("v1", v1.DisplayName).Observe("v2", v2.DisplayName);
            c.Step(v2.DisplayName == name, "the current version shows the colony's name");
            c.Step(v1.DisplayName == name + " (former)", "the former version is marked");
            c.Step(CompMakerTags.Of(old).Tags.First(t => t.version == 1).DisplayName == name + " (former)", "so is its tag on an item, as a copy");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Decline);
            AgeCooldown();
            int letters = Find.LetterStack.LettersListForReading.Count(l => l is ChoiceLetter_FoundingOffer);
            var quest = ColonyChange.Start(master, other);
            if (!Kit.Require(ctx, Decline, (quest != null, "a second change quest started"))) yield break;
            int founded = colonyNow.Known.Count(t => t.IsColony), percent = v2.percent;
            Produce(master, GearClassifier.DefsIn(other).First(d => d.HasComp(typeof(CompQuality))), QualityCategory.Masterwork, 12);
            FinishVisit(quest);
            c.Step(PartOf<QuestPart_ChooseSpeciality>(quest).Pending, "the pick is pending");
            ClosePicker();
            PartOf<QuestPart_ChooseSpeciality>(quest).Decline();
            c.Step(quest.State == QuestState.EndedFailed, "declining fails the quest");
            c.Step(colonyNow.Speciality == v2 && colonyNow.Known.Count(t => t.IsColony) == founded && v2.percent == percent && !v2.reduced, "the current speciality is the same version at the same size");
            c.Step(ColonyTraditions.IsColonyMaster(master), "the master keeps the trait");
            c.Step(Find.LetterStack.LettersListForReading.Count(l => l is ChoiceLetter_FoundingOffer) == letters && ColonyChange.Active == null, "no founding quest is offered and no quest is left running");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Fail);
            var quest = ColonyChange.Start(master, other);
            if (!Kit.Require(ctx, Fail, (quest != null, "a third change quest started"))) yield break;
            quest.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Step(colonyNow.Speciality == v2 && !v2.reduced && v2.version == 2, "a failed quest changes nothing");
            c.Step(ColonyChange.WhyNot() == null, "and a new one can start, as the cooldown is from the last founding");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Once);
            int v1Size = v1.percent, v2Size = v2.percent;
            var v3 = colonyNow.Found(category, bonuses[0]);
            c.Step(v3.version == 3 && colonyNow.Speciality == v3, "version 3 is current");
            c.Step(v2.reduced && v2.percent == v2Size * 2 / 3, "version 2 is cut to two thirds, rounded down");
            c.Step(v1.percent == v1Size && v1.reduced, "version 1 is not cut again");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Paused);
            AgeCooldown();
            var lone = workers[2];
            var heir = workers[3];
            // Only one master can take it: dismiss the others by removing their trait.
            foreach (var m in workers.Where(ColonyTraditions.IsColonyMaster).ToList())
                m.story.traits.RemoveTrait(m.story.traits.GetTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman));
            QuestPart_GrantMastery.Grant(lone);
            var quest = ColonyChange.Start(lone, category);
            if (!Kit.Require(ctx, Paused, (quest != null, "the change quest started for the only master"))) yield break;
            var part = PartOf<QuestPart_Successor>(quest);
            Produce(lone, item, QualityCategory.Excellent, 4);
            lone.Kill(null);
            part.Review();
            c.Step(part.Pending && part.Paused && !Find.WindowStack.IsOpen<Dialog_NameSuccessor>(), "with no master left the quest is paused and opens no dialog");
            c.Step(quest.State == QuestState.Ongoing && !part.QuestActionAvailable, "the quest still runs and offers no button");
            c.Step(part.DescriptionPart.Contains("paused"), "its description says it is paused");
            part.Review();
            c.Step(!Find.WindowStack.IsOpen<Dialog_NameSuccessor>(), "it keeps waiting");
            QuestPart_GrantMastery.Grant(heir);
            part.Review();
            c.Step(!part.Paused && Find.WindowStack.IsOpen<Dialog_NameSuccessor>() && part.QuestActionAvailable, "a new master makes it ask for a successor");
            Find.WindowStack.TryRemove(typeof(Dialog_NameSuccessor));
            c.Step(part.Appoint(heir) && PartOf<QuestPart_CraftingGoals>(quest).candidate == heir && PartOf<QuestPart_CraftingGoals>(quest).items == 4, "the new master takes over and the count carries");
            quest.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            AgeCooldown();
            var runner = workers[4];
            QuestPart_GrantMastery.Grant(runner);
            var quest = ColonyChange.Start(runner, other);
            if (!Kit.Require(ctx, Before, (quest != null, "a change quest started to save"))) yield break;
            Produce(runner, GearClassifier.DefsIn(other).First(d => d.HasComp(typeof(CompQuality))), QualityCategory.Excellent, 5);
            ctx.Remember("fp", Fingerprint(colonyNow));
            ctx.Remember("available", ColonyChange.AvailableAtTick.ToString());
            c.Observe("fingerprint", Fingerprint(colonyNow));
            c.Conclude();
        }

        yield return Wait.Reload();
    }
}
