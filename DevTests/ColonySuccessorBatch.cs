using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// A colony quest's candidate is replaced by a successor when they die, are kidnapped, banished or leave, or when the player
// switches. The item count carries over; Crafting 14 and the masterpiece are the successor's own.
public sealed class ColonySuccessorBatch : Batch
{
    private const string P = "makersmark.colonysuccessor.";
    private const string Canary = P + "canary", Kill = P + "killing-the-candidate-asks-for-a-successor-and-the-count-carries-over",
        Kidnap = P + "kidnapping-asks-for-a-successor", Banish = P + "banishment-asks-for-a-successor", Leave = P + "leaving-the-colony-asks-for-a-successor",
        Switch = P + "a-voluntary-switch-behaves-the-same", Later = P + "the-successors-later-items-add-to-the-count",
        Back = P + "a-rescued-candidate-can-be-switched-back-to", Rule = P + "the-successor-rule-is-a-parameter",
        Before = P + "before-reload", Pending = P + "reload-keeps-the-pending-successor";

    public override string Id => "makersmark-colonysuccessor";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "a quest has a successor part and the watch component exists"),
        new PlannedCase(Kill, Levels.PlayerWorkflow, "a dead candidate leaves the quest asking for a successor; naming one keeps the item count, resets the masterpiece and takes Crafting 14 from the successor"),
        new PlannedCase(Kidnap, Levels.PlayerWorkflow, "a kidnapped candidate leaves the quest asking for a successor"),
        new PlannedCase(Banish, Levels.PlayerWorkflow, "a banished candidate leaves the quest asking for a successor"),
        new PlannedCase(Leave, Levels.PlayerWorkflow, "a candidate who leaves the player's faction leaves the quest asking for a successor"),
        new PlannedCase(Switch, Levels.PlayerWorkflow, "a switch with no loss carries the count over and resets the personal goals, as a loss does"),
        new PlannedCase(Later, Levels.Mechanical, "the successor's Excellent items add to the carried count and the former candidate's do not"),
        new PlannedCase(Back, Levels.PlayerWorkflow, "a rescued candidate is not restored on their own but can be named again"),
        new PlannedCase(Rule, Levels.Mechanical, "the colony-master rule accepts a master and rejects a colonist who is not one; the founding rule is the reverse"),
        new PlannedCase(Before, Levels.Mechanical, "a quest with a pending successor is prepared for a reload"),
        new PlannedCase(Pending, Levels.Mechanical, "after a reload the quest still asks for a successor and naming one works"),
    };

    private static Quest Ongoing(Pawn candidate) => Find.QuestManager.QuestsListForReading.FirstOrDefault(q =>
        q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing && q.PartsListForReading.OfType<QuestPart_CraftingGoals>().Any(g => g.candidate == candidate));

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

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

    private static void SetCrafting(Pawn pawn, int level) => pawn.skills.GetSkill(SkillDefOf.Crafting).Level = level;

    private static bool AskingForSuccessor(QuestPart_Successor part) => part.Pending && Find.WindowStack.IsOpen<Dialog_NameSuccessor>();

    private static void CloseDialog() => Find.WindowStack.TryRemove(typeof(Dialog_NameSuccessor));

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);

        if (index == 1)
        {
            var c = ctx.Begin(Pending);
            var successor = Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber.ToString() == ctx.Recall("successor"));
            var quest = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing);
            var part = PartOf<QuestPart_Successor>(quest);
            if (!Kit.Require(ctx, Pending, (part != null && successor != null, "the quest and the successor survived the reload"))) yield break;
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            c.Step(part.Pending && part.QuestActionAvailable, "the quest still asks for a successor");
            c.Step(goals.items == 5, "the carried count is still 5, not " + goals.items);
            part.QuestActionInvoke();
            c.Step(Find.WindowStack.IsOpen<Dialog_NameSuccessor>(), "the button reopens the dialog");
            CloseDialog();
            part.Appoint(successor);
            c.Step(!part.Pending && goals.candidate == successor && goals.items == 5, "naming a successor after the reload works and keeps the count");
            c.Conclude();
            yield break;
        }

        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var other = categories.First(k => k != category && GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        var workers = Enumerable.Range(0, 8).Select(i => Kit.Worker(ctx, new IntVec3(shop.minX + 1 + i % 4 * 2, 0, shop.minZ + 1 + i / 4 * 3), WorkTypeDefOf.Smithing, SkillDefOf.Crafting)).ToList();
        foreach (var w in workers) SetCrafting(w, 6);
        var offer = ColonyQuestOffer.Current;
        Quest Start(Pawn candidate) => offer.StartFounding(candidate, category);
        // A quest with 5 items and a masterpiece for a skilled candidate: only the count should carry over.
        Quest Prepare(Pawn candidate)
        {
            SetCrafting(candidate, 14);
            var quest = Start(candidate);
            Produce(candidate, item, QualityCategory.Excellent, 4);
            Produce(candidate, item, QualityCategory.Masterwork, 1);
            Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));
            return quest;
        }

        {
            var c = ctx.Begin(Canary);
            var q = Prepare(workers[0]);
            c.Step(PartOf<QuestPart_Successor>(q) != null && ColonyQuestWatch.Current != null, "the quest has a successor part and the watch component is on the game");
            c.Step(PartOf<QuestPart_CraftingGoals>(q).items == 5 && PartOf<QuestPart_CraftingGoals>(q).masterpiece, "the prepared quest has 5 items and a masterpiece");
            PartOf<QuestPart_ChooseSpeciality>(q)?.Decline();
            q.End(QuestEndOutcome.Fail, sendLetter: false);
            c.Conclude();
        }

        {
            var c = ctx.Begin(Kill);
            var dead = workers[0];
            SetCrafting(dead, 14);
            var q = Prepare(dead);
            var part = PartOf<QuestPart_Successor>(q);
            var goals = PartOf<QuestPart_CraftingGoals>(q);
            part.Review();
            c.Step(!part.Pending, "a living candidate does not ask for a successor");
            dead.Kill(null);
            part.Review();
            c.Step(AskingForSuccessor(part), "the dead candidate leaves the quest asking for a successor with the dialog open");
            c.Step(part.QuestActionAvailable, "the quest shows its button");
            CloseDialog();
            var heir = workers[1];
            c.Step(SuccessorRules.IsEligible(heir, SuccessorRule.Eligible), "a Crafting 6 colonist can be named");
            part.Appoint(heir);
            c.Step(goals.candidate == heir && !part.Pending, "the successor is now the candidate");
            c.Step(goals.items == 5, "the item count carried over, not " + goals.items);
            c.Step(!goals.masterpiece && !goals.SkillMet && !goals.Signalled, "the masterpiece and Crafting 14 are the successor's own");
            c.Step(PartOf<QuestPart_GrantMastery>(q).candidate == heir && PartOf<QuestPart_ChooseSpeciality>(q).candidate == heir, "the grant and the pick follow the new candidate");
            c.Conclude();
            ctx.Remember("q-kill", "ok");
        }

        {
            var c = ctx.Begin(Kidnap);
            var victim = workers[2];
            var q = Prepare(victim);
            var part = PartOf<QuestPart_Successor>(q);
            var captor = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer);
            var raider = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Villager, null));
            captor.kidnapped.Kidnap(victim, raider);
            part.Review();
            c.Step(AskingForSuccessor(part), "the kidnapped candidate leaves the quest asking for a successor");
            CloseDialog();
            part.Appoint(workers[3]);
            c.Step(PartOf<QuestPart_CraftingGoals>(q).items == 5 && !PartOf<QuestPart_CraftingGoals>(q).masterpiece, "the count carried over and the masterpiece did not");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Banish);
            var q = Prepare(workers[4]);
            var part = PartOf<QuestPart_Successor>(q);
            PawnBanishUtility.Banish(workers[4]);
            part.Review();
            c.Step(AskingForSuccessor(part), "the banished candidate leaves the quest asking for a successor");
            CloseDialog();
            part.Appoint(workers[5]);
            c.Step(PartOf<QuestPart_CraftingGoals>(q).candidate == workers[5] && PartOf<QuestPart_CraftingGoals>(q).items == 5, "the successor continues with the count");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Leave);
            var q = Prepare(workers[6]);
            var part = PartOf<QuestPart_Successor>(q);
            workers[6].SetFaction(null);
            part.Review();
            c.Step(AskingForSuccessor(part), "a candidate who left the player's faction leaves the quest asking for a successor");
            CloseDialog();
            part.Appoint(workers[7]);
            c.Step(PartOf<QuestPart_CraftingGoals>(q).candidate == workers[7], "the successor was named");
            c.Conclude();
        }

        // workers[5] and [7] are candidates of ongoing quests now; use the survivors for the rest.
        var fresh = Enumerable.Range(0, 3).Select(i => Kit.Worker(ctx, new IntVec3(shop.minX + 1 + i * 2, 0, shop.minZ + 6), WorkTypeDefOf.Smithing, SkillDefOf.Crafting)).ToList();
        foreach (var w in fresh) SetCrafting(w, 6);
        Quest quest5 = Ongoing(workers[5]);
        {
            // Retire the earlier quests so only the quest under test counts.
            foreach (var w in new[] { workers[1], workers[3], workers[7] })
            {
                var old = Ongoing(w);
                old?.End(QuestEndOutcome.Fail, sendLetter: false);
            }
            quest5?.End(QuestEndOutcome.Fail, sendLetter: false);
        }

        Quest sw;
        {
            var c = ctx.Begin(Switch);
            var holder = fresh[0];
            sw = Prepare(holder);
            var part = PartOf<QuestPart_Successor>(sw);
            var goals = PartOf<QuestPart_CraftingGoals>(sw);
            c.Step(part.QuestActionAvailable && !part.Pending, "the button is offered to switch even though nobody was lost");
            part.QuestActionInvoke();
            c.Step(Find.WindowStack.IsOpen<Dialog_NameSuccessor>(), "the button opens the dialog");
            CloseDialog();
            part.Appoint(fresh[1]);
            c.Step(goals.candidate == fresh[1] && goals.items == 5 && !goals.masterpiece && !goals.SkillMet, "a voluntary switch carries the count and resets the personal goals");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Later);
            var goals = PartOf<QuestPart_CraftingGoals>(sw);
            Produce(fresh[1], item, QualityCategory.Excellent, 3);
            c.Step(goals.items == 8, "three Excellent items by the successor bring the count to 8, not " + goals.items);
            Produce(fresh[0], item, QualityCategory.Excellent, 3);
            c.Step(goals.items == 8, "the former candidate's items no longer count");
            Produce(fresh[1], item, QualityCategory.Masterwork, 1);
            c.Step(goals.masterpiece && goals.items == 9, "the successor's masterpiece counts as theirs");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Back);
            var part = PartOf<QuestPart_Successor>(sw);
            var goals = PartOf<QuestPart_CraftingGoals>(sw);
            c.Step(goals.candidate == fresh[1], "the former candidate was not restored on their own");
            part.Appoint(fresh[0]);
            c.Step(goals.candidate == fresh[0] && goals.items == 9, "the player can name the former candidate again and the count stays");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Rule);
            var master = fresh[2];
            master.story.traits.GainTrait(new Trait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman, 0, true));
            c.Step(SuccessorRules.IsEligible(master, SuccessorRule.ColonyMaster) && !SuccessorRules.IsEligible(fresh[1], SuccessorRule.ColonyMaster), "the colony-master rule accepts a master and rejects another colonist");
            c.Step(!SuccessorRules.IsEligible(master, SuccessorRule.Eligible) && SuccessorRules.IsEligible(fresh[1], SuccessorRule.Eligible), "the founding rule is the reverse");
            c.Step(SuccessorRules.Candidates(SuccessorRule.ColonyMaster).Contains(master), "the candidate list follows the rule");
            c.Conclude();
            master.story.traits.RemoveTrait(master.story.traits.GetTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman));
        }

        {
            // Leave a quest asking for a successor, with 5 items, to carry across the reload.
            var c = ctx.Begin(Before);
            sw.End(QuestEndOutcome.Fail, sendLetter: false);
            var holder = fresh[0];
            var q = Prepare(holder);
            var part = PartOf<QuestPart_Successor>(q);
            holder.Kill(null);
            part.Review();
            CloseDialog();
            c.Step(part.Pending, "the quest is asking for a successor");
            ctx.Remember("successor", fresh[1].thingIDNumber.ToString());
            c.Conclude();
        }
        yield return Wait.Reload();
    }
}
