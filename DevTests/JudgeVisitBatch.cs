using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;
using Verse.AI.Group;

namespace MakersMark.DevTests;

// The judge's visit stage of the founding quest: offered once all three goals are met, completes the quest when the judge
// leaves satisfied, reopens after 15 days with the goals intact when it goes wrong, sends a wandering judge when every faction is
// hostile, and survives a save.
public sealed class JudgeVisitBatch : Batch
{
    private const string P = "makersmark.judgevisit.";
    private const string Canary = P + "canary", Offered = P + "the-visit-is-offered-only-when-all-three-goals-are-met",
        Completed = P + "a-completed-visit-grants-the-trait-and-opens-the-picker", Killed = P + "killing-the-judge-reopens-the-visit-after-the-cooldown",
        Early = P + "a-judge-who-turns-hostile-or-leaves-early-fails-the-visit", Wanderer = P + "with-every-faction-hostile-a-wandering-judge-comes",
        Reload = P + "a-visit-in-progress-survives-a-reload", Taken = P + "a-judge-kidnapped-or-taken-off-the-map-after-the-stay-fails-the-visit",
        Departing = P + "a-judge-still-here-after-a-failed-ritual-walks-off-before-the-next-comes";

    public override string Id => "makersmark-judgevisit";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "a specialist faction has a free master who can judge"),
        new PlannedCase(Offered, Levels.PlayerWorkflow, "with two of three goals no judge comes; the third goal brings a master of a non-hostile faction and holds back the trait"),
        new PlannedCase(Completed, Levels.PlayerWorkflow, "a judge who stays the full time and leaves completes the stage: the trait is granted and the picker opens"),
        new PlannedCase(Killed, Levels.PlayerWorkflow, "a dead judge fails the visit, the goals stay met, no trait is granted, and after the cooldown a new judge comes"),
        new PlannedCase(Early, Levels.Mechanical, "a judge whose faction turns hostile, and one who leaves before the stay is over, each fail the visit"),
        new PlannedCase(Taken, Levels.Mechanical, "a judge kidnapped after the full stay, and one taken off the map without walking, each fail the visit instead of counting as satisfied"),
        new PlannedCase(Departing, Levels.Mechanical, "after a failed ritual the judge on the map is left to their lord; no new judge comes until they have walked off, and a master judge is back in the world pawn pool"),
        new PlannedCase(Wanderer, Levels.PlayerWorkflow, "with every faction hostile an elder is not possible and a judge with no faction comes and stays"),
        new PlannedCase(Reload, Levels.Mechanical, "after a reload the visit is still running with the same judge and lord, and finishing it completes the quest"),
    };

    private static Thing Craft(ThingDef def, QualityCategory quality)
    {
        var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
        return thing;
    }

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count) =>
        Find.QuestManager.Notify_ThingsProduced(worker, Enumerable.Range(0, count).Select(_ => Craft(def, quality)).ToList());

    private static void SetCrafting(Pawn pawn, int level) => pawn.skills.GetSkill(SkillDefOf.Crafting).Level = level;

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

    private static void Relate(Faction faction, FactionRelationKind kind)
    {
        if (faction != null) faction.SetRelation(new FactionRelation { other = Faction.OfPlayer, kind = kind });
    }

    private static void ClosePicker() => Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));

    private static Quest Start(Pawn candidate, GearCategory category) => ColonyQuestOffer.Current.StartFounding(candidate, category);

    private static void FinishGoals(Quest quest, Pawn candidate, ThingDef item)
    {
        Produce(candidate, item, QualityCategory.Excellent, 12);
        Produce(candidate, item, QualityCategory.Masterwork, 1);
        SetCrafting(candidate, 14);
        PartOf<QuestPart_CraftingGoals>(quest).Check();
    }

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            var quest = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing && PartOf<QuestPart_JudgeVisit>(q)?.kind == JudgeKind.Wanderer && PartOf<QuestPart_JudgeVisit>(q).state == JudgeVisitState.Visiting);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            if (!Kit.Require(ctx, Reload, (visit != null, "the founding quest survived the reload"))) yield break;
            c.Observe("state", visit.state).Observe("kind", visit.kind);
            c.Step(visit.state == JudgeVisitState.Visiting && visit.kind == JudgeKind.Wanderer, "the visit is still running with the wandering judge");
            c.Step(visit.judge != null && visit.judge.thingIDNumber.ToString() == ctx.Recall("judge") && visit.judge.Spawned, "the judge is the same pawn and is on the map");
            c.Step(visit.judge.GetLord()?.LordJob is LordJob_VisitColony, "the judge is still under a visit lord");
            var candidate = PartOf<QuestPart_GrantMastery>(quest).candidate;
            c.Step(candidate != null && candidate.thingIDNumber.ToString() == ctx.Recall("third"), "the grant still names the candidate");
            c.Step(candidate != null && !ColonyTraditions.IsColonyMaster(candidate), "the candidate is not a master while the judge is still here");
            var judge = visit.judge;
            visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
            judge.ExitMap(false, Verse.Rot4.North);
            visit.Review();
            c.Observe("state after leaving", visit.state).Observe("judge dead", judge.Dead).Observe("judge spawned", judge.Spawned)
                .Observe("judge faction", judge.Faction?.Name ?? "none").Observe("judge hostile", judge.HostileTo(Faction.OfPlayer))
                .Observe("judge kidnapped", judge.IsKidnapped()).Observe("judge in world", Find.WorldPawns.Contains(judge))
                .Observe("judge mental state", judge.MentalStateDef?.defName ?? "none");
            c.Step(visit.state == JudgeVisitState.Done, "the stage is done once the judge has left");
            c.Step(ColonyTraditions.IsColonyMaster(candidate), "the candidate is a master");
            c.Step(PartOf<QuestPart_ChooseSpeciality>(quest).Pending, "the founding is pending");
            ClosePicker();
            c.Conclude();
            yield break;
        }

        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        Pawn Make(int dx, int dz)
        {
            var pawn = Kit.Worker(ctx, new IntVec3(shop.minX + dx, 0, shop.minZ + dz), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
            SetCrafting(pawn, 6);
            return pawn;
        }
        var first = Make(1, 1);
        var second = Make(3, 1);
        var third = Make(5, 1);

        // The test world's factions all start hostile: make the one with the most free masters a neutral neighbour.
        var friend = Find.FactionManager.AllFactionsListForReading.Where(f => MakersMarkWorld.CanSpecialise(f) && !f.def.permanentEnemy).OrderByDescending(f => FreeMasters.Of(f).Count()).FirstOrDefault();
        Relate(friend, FactionRelationKind.Neutral);

        {
            var c = ctx.Begin(Canary);
            var kind = JudgeVisits.PickKind(out var factions);
            c.Observe("kind", kind).Observe("factions", factions.Count).Observe("free masters", FreeMasters.All().Count());
            foreach (var f in Find.FactionManager.AllFactionsListForReading.Where(MakersMarkWorld.CanSpecialise))
                c.Note(f.Name + ": hostile " + f.HostileTo(Faction.OfPlayer) + ", free masters " + FreeMasters.Of(f).Count());
            c.Step(kind == JudgeKind.Master, "a non-hostile faction has a free master");
            c.Step(factions.All(f => !f.HostileTo(Faction.OfPlayer) && FreeMasters.Of(f).Any()), "every candidate faction is non-hostile and has a free master");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Offered);
            var quest = Start(first, category);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            if (!Kit.Require(ctx, Offered, (visit != null, "the founding quest has a visit stage"))) yield break;
            Produce(first, item, QualityCategory.Excellent, 12);
            SetCrafting(first, 14);
            PartOf<QuestPart_CraftingGoals>(quest).Check();
            c.Step(visit.state == JudgeVisitState.Idle && visit.judge == null, "with the items and the skill but no masterpiece, no judge comes");
            Produce(first, item, QualityCategory.Masterwork, 1);
            c.Step(visit.state == JudgeVisitState.Visiting && visit.judge != null && visit.judge.Spawned, "the third goal brings a judge onto the map");
            c.Observe("judge", visit.judge?.LabelShort);
            c.Step(visit.kind == JudgeKind.Master && visit.judge.Faction != null && !visit.judge.Faction.HostileTo(Faction.OfPlayer), "the judge is a master of a non-hostile faction");
            c.Step(visit.judge.GetLord()?.LordJob is LordJob_VisitColony, "the judge is a visitor under the visit lord");
            c.Step(!ColonyTraditions.IsColonyMaster(first) && !Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "no trait is granted and no picker opens while the judge is here");
            ctx.Remember("first", first.thingIDNumber.ToString());
            c.Conclude();
        }

        {
            var c = ctx.Begin(Completed);
            var quest = Find.QuestManager.QuestsListForReading.First(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && PartOf<QuestPart_CraftingGoals>(q)?.candidate == first);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            // A judge who leaves before the stay is over has not finished: checked on the next judge below.
            visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
            visit.judge.ExitMap(false, Verse.Rot4.North);
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Done, "the stage is done once the judge has stayed and left");
            c.Step(ColonyTraditions.IsColonyMaster(first), "the candidate became a master craftsman");
            c.Step(PartOf<QuestPart_ChooseSpeciality>(quest).Pending && Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the founding is pending and the picker is open");
            ClosePicker();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Killed);
            var quest = Start(second, category);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            FinishGoals(quest, second, item);
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            if (!Kit.Require(ctx, Killed, (visit.state == JudgeVisitState.Visiting, "a visit started"))) yield break;
            var judge = visit.judge;
            judge.Kill(null);
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting, "the dead judge fails the visit and the stage waits");
            int now = Find.TickManager.TicksGame;
            c.Step(visit.retryAtTick - now == QuestPart_JudgeVisit.RetryTicks, "the retry is 15 days away");
            c.Step(goals.ItemsMet && goals.masterpiece && goals.SkillMet, "the goals are intact");
            c.Step(!ColonyTraditions.IsColonyMaster(second) && quest.State == QuestState.Ongoing, "no trait is granted and the quest is still running");
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting, "the stage keeps waiting before the cooldown is over");
            visit.retryAtTick = now;
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Visiting && visit.judge != null && visit.judge != judge && visit.judge.Spawned, "after the cooldown a new judge comes");
            ctx.Remember("second", second.thingIDNumber.ToString());
            c.Conclude();
        }

        {
            var c = ctx.Begin(Early);
            var quest = Find.QuestManager.QuestsListForReading.First(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && PartOf<QuestPart_CraftingGoals>(q)?.candidate == second);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            var faction = visit.judge.Faction;
            Relate(faction, FactionRelationKind.Hostile);
            c.Step(faction.HostileTo(Faction.OfPlayer), "the judge's faction turns hostile");
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting, "the hostile judge fails the visit");
            // No new judge comes while the last one is still on the map: see them off first.
            var hostile = visit.departingJudge;
            if (hostile != null && hostile.Spawned) hostile.ExitMap(false, Verse.Rot4.North);
            Relate(faction, FactionRelationKind.Neutral);
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Visiting, "a new judge comes");
            visit.judge.ExitMap(false, Verse.Rot4.North);
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting && !ColonyTraditions.IsColonyMaster(second), "a judge who leaves on the first day fails the visit and grants nothing");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Taken);
            var quest = Find.QuestManager.QuestsListForReading.First(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && PartOf<QuestPart_CraftingGoals>(q)?.candidate == second);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.Review();
            if (!Kit.Require(ctx, Taken, (visit.state == JudgeVisitState.Visiting, "a new judge came"))) yield break;
            var judge = visit.judge;
            var captor = Find.FactionManager.AllFactionsListForReading.First(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && f != judge.Faction && f.HostileTo(Faction.OfPlayer));
            var kidnapper = PawnGenerator.GeneratePawn(new PawnGenerationRequest(captor.RandomPawnKind() ?? PawnKindDefOf.Villager, captor));
            visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
            captor.kidnapped.Kidnap(judge, kidnapper);
            visit.Review();
            c.Observe("state after kidnapping", visit.state);
            c.Step(visit.state == JudgeVisitState.Waiting && !ColonyTraditions.IsColonyMaster(second), "a judge kidnapped after the full stay fails the visit and grants nothing");
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.Review();
            if (!Kit.Require(ctx, Taken, (visit.state == JudgeVisitState.Visiting, "another judge came"))) yield break;
            judge = visit.judge;
            visit.visitStartTick = Find.TickManager.TicksGame - QuestPart_JudgeVisit.VisitTicks;
            // Taken away without walking off, as into a shuttle or a caravan: off the map, alive, in the world.
            judge.GetLord()?.Notify_PawnLost(judge, PawnLostCondition.Vanished);
            judge.DeSpawn();
            Find.WorldPawns.PassToWorld(judge);
            visit.Review();
            c.Observe("state after removal", visit.state);
            c.Step(visit.state == JudgeVisitState.Waiting && !ColonyTraditions.IsColonyMaster(second), "a judge taken off the map without walking off fails the visit");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Departing);
            var quest = Find.QuestManager.QuestsListForReading.First(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && PartOf<QuestPart_CraftingGoals>(q)?.candidate == second);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.Review();
            if (!Kit.Require(ctx, Departing, (visit.state == JudgeVisitState.Visiting && visit.kind == JudgeKind.Master, "a master judge came"))) yield break;
            var judge = visit.judge;
            visit.ResolveRitual(false);
            c.Step(visit.state == JudgeVisitState.Waiting && judge.Spawned && judge.GetLord()?.LordJob is LordJob_VisitColony, "a failed ritual leaves the judge on the map under their visit lord");
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.ritualBlockedUntilTick = visit.retryAtTick;
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting && visit.judge == null, "no second judge comes while the first is still here");
            judge.ExitMap(false, Verse.Rot4.North);
            c.Step(Find.WorldPawns.Contains(judge) && !judge.Dead, "the master walks off into the world pawn pool");
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.Review();
            // The next judge may be the same master again: they are back in the pool.
            c.Step(visit.state == JudgeVisitState.Visiting && visit.judge != null && visit.judge.Spawned && visit.judge.GetLord()?.LordJob is LordJob_VisitColony, "once they have gone, the next judge comes");
            // Leave the stage waiting with nobody on the map, so it brings nobody during the rest of the batch.
            visit.judge.ExitMap(false, Verse.Rot4.North);
            visit.Review();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Wanderer);
            foreach (var f in Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && !f.Hidden))
                Relate(f, FactionRelationKind.Hostile);
            var kind = JudgeVisits.PickKind(out var factions);
            c.Observe("kind", kind);
            c.Step(kind == JudgeKind.Wanderer && factions.Count == 0, "no faction can send a master or an elder");
            var quest = Start(third, category);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            FinishGoals(quest, third, item);
            c.Step(visit.state == JudgeVisitState.Visiting && visit.kind == JudgeKind.Wanderer, "a wandering judge comes");
            c.Step(visit.judge != null && visit.judge.Faction == null && visit.judge.Spawned && visit.judge.GetLord()?.LordJob is LordJob_VisitColony, "the judge has no faction and is a visitor");
            c.Step(!visit.judge.HostileTo(Faction.OfPlayer), "the judge is not an enemy");
            ctx.Remember("judge", visit.judge.thingIDNumber.ToString());
            ctx.Remember("third", third.thingIDNumber.ToString());
            c.Conclude();
        }

        yield return Wait.Reload();
    }
}
