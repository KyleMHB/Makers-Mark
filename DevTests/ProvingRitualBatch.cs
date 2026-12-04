using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;
using Verse.AI.Group;

namespace MakersMark.DevTests;

// The proving ritual: with Makers and Takers' Self-made Loved in the colony's primary ideoligion it stands in for the judge's visit.
// Run in the "takers" set for the ritual itself, and in the default set to prove that without Makers and Takers its defs are not
// loaded and nothing errors.
public sealed class ProvingRitualBatch : Batch
{
    private const string P = "makersmark.proving.";
    private const string Canary = P + "canary", Absent = P + "without-makers-and-takers-the-ritual-is-absent-and-nothing-errors",
        Needs = P + "the-ritual-needs-self-made-loved-in-the-primary-ideoligion", Installed = P + "the-ritual-is-added-to-a-loved-ideoligion-once",
        Alternative = P + "once-the-goals-are-met-the-ritual-is-offered-beside-the-visit", Chances = P + "ritual-quality-sets-the-chance-of-success",
        Held = P + "a-held-ritual-settles-the-stage-by-its-verdict", Success = P + "a-successful-ritual-completes-the-quest",
        Failure = P + "a-failed-ritual-reopens-the-stage-after-the-cooldown", Reload = P + "a-failed-ritual-cooldown-and-the-ritual-survive-a-reload";

    public override string Id => "makersmark-proving";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "a colonist can be named and, with Makers and Takers, the ritual and Self-made Loved exist"),
        new PlannedCase(Absent, Levels.Mechanical, "without Makers and Takers the ritual's defs are absent, the colony does not hold Loved, nothing is installed and the visit stage works"),
        new PlannedCase(Needs, Levels.PlayerWorkflow, "a primary ideoligion without Self-made Loved cannot hold the ritual and does not get it"),
        new PlannedCase(Installed, Levels.PlayerWorkflow, "a primary ideoligion with Self-made Loved gets the ritual precept, filled from its pattern, and only once"),
        new PlannedCase(Alternative, Levels.PlayerWorkflow, "before the goals are met no ritual can be held; once they are, the ritual can be held beside the visit and only the candidate can fill its role"),
        new PlannedCase(Chances, Levels.Mechanical, "the chance of success rises with ritual quality from about 30% to 80%"),
        new PlannedCase(Held, Levels.PlayerWorkflow, "a ritual held at a ritual spot ends with a verdict that settles the stage: success completes it, failure starts the cooldown"),
        new PlannedCase(Success, Levels.PlayerWorkflow, "a successful ritual makes the candidate a master and opens the picker, like a satisfied judge"),
        new PlannedCase(Failure, Levels.PlayerWorkflow, "a failed ritual waits 15 days, keeps the goals, blocks the ritual until then and brings a judge after"),
        new PlannedCase(Reload, Levels.Mechanical, "after a reload the failed ritual's cooldown is still running and the ritual precept is still in the ideoligion"),
    };

    private static Thing Craft(ThingDef def, QualityCategory quality)
    {
        var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Colony);
        return thing;
    }

    private static void Produce(Pawn worker, ThingDef def, QualityCategory quality, int count) =>
        Find.QuestManager.Notify_ThingsProduced(worker, Enumerable.Range(0, count).Select(_ => Craft(def, quality)).ToList());

    private static T PartOf<T>(Quest q) where T : QuestPart => q?.PartsListForReading.OfType<T>().FirstOrDefault();

    private static void Relate(Faction faction, FactionRelationKind kind)
    {
        if (faction != null) faction.SetRelation(new FactionRelation { other = Faction.OfPlayer, kind = kind });
    }

    private static void ClosePicker() => Find.WindowStack.TryRemove(typeof(Dialog_ChooseSpeciality));

    // A judge left on the map by a failed ritual is gone long before the 15-day cooldown ends; no new judge comes while they stay.
    private static void SeeOffJudge(QuestPart_JudgeVisit visit)
    {
        if (visit.departingJudge != null && visit.departingJudge.Spawned) visit.departingJudge.ExitMap(false, Rot4.North);
    }

    private static void FinishGoals(Quest quest, Pawn candidate, ThingDef item)
    {
        Produce(candidate, item, QualityCategory.Excellent, 12);
        Produce(candidate, item, QualityCategory.Masterwork, 1);
        candidate.skills.GetSkill(SkillDefOf.Crafting).Level = 14;
        PartOf<QuestPart_CraftingGoals>(quest).Check();
    }

    private static Ideo MakeIdeo(MemeDef selfMade, PreceptDef loved, bool holdLoved)
    {
        var forced = holdLoved ? new List<MemeDef> { selfMade } : null;
        var disallowed = holdLoved ? null : new List<MemeDef> { selfMade };
        var ideo = IdeoGenerator.GenerateIdeo(new IdeoGenerationParms(Faction.OfPlayer.def, false, null, disallowed, forced));
        Find.IdeoManager.Add(ideo);
        foreach (var precept in ideo.PreceptsListForReading.Where(p => p.def.issue == loved.issue).ToList()) ideo.RemovePrecept(precept);
        if (holdLoved) ideo.AddPrecept(PreceptMaker.MakePrecept(loved), init: true);
        return ideo;
    }

    private static Precept_Ritual RitualOf(Ideo ideo) => ideo.PreceptsListForReading.OfType<Precept_Ritual>().FirstOrDefault(p => p.def.defName == ProvingRitual.RitualName);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);

        var ritualDef = DefDatabase<PreceptDef>.GetNamedSilentFail(ProvingRitual.RitualName);
        var loved = DefDatabase<PreceptDef>.GetNamedSilentFail(ProvingRitual.LovedName);
        var meme = DefDatabase<MemeDef>.GetNamedSilentFail("GearOrigin_SelfMade");
        bool takers = ritualDef != null && loved != null && meme != null && ModsConfig.IdeologyActive;

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            if (!takers)
            {
                c.NotApplicable("Makers and Takers is not loaded");
                yield break;
            }
            var quest = Find.QuestManager.QuestsListForReading.FirstOrDefault(q => q.root == MakersMarkQuestDefOf.MakersMark_Founding && q.State == QuestState.Ongoing && PartOf<QuestPart_JudgeVisit>(q)?.ritualBlockedUntilTick > 0);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            if (!Kit.Require(ctx, Reload, (visit != null, "the founding quest with a failed ritual survived the reload"))) yield break;
            var ideo = Faction.OfPlayer.ideos.PrimaryIdeo;
            c.Observe("state", visit.state).Observe("blocked until", visit.ritualBlockedUntilTick).Observe("now", Find.TickManager.TicksGame);
            c.Step(visit.state == JudgeVisitState.Waiting && visit.ritualBlockedUntilTick == visit.retryAtTick, "the stage is still waiting and the ritual is still blocked until the retry");
            c.Step(!visit.RitualOpen, "the ritual is not open during the cooldown");
            c.Step(ProvingRitual.ColonyHoldsLoved() && RitualOf(ideo) != null && RitualOf(ideo).behavior != null, "the colony still holds Loved and the ritual precept is still filled");
            c.Step(ProvingRitual.CantHoldReason() != null, "the ritual cannot be held during the cooldown");
            SeeOffJudge(visit);
            visit.retryAtTick = Find.TickManager.TicksGame;
            visit.ritualBlockedUntilTick = Find.TickManager.TicksGame;
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Visiting && visit.RitualOpen, "after the cooldown a judge comes and the ritual is open again");
            c.Conclude();
            yield break;
        }

        var categories = MasteryRules.Categories();
        var category = categories.First(k => GearClassifier.DefsIn(k).Any(d => d.HasComp(typeof(CompQuality))));
        var item = GearClassifier.DefsIn(category).First(d => d.HasComp(typeof(CompQuality)));
        var shop = Kit.Area(ctx, 9, 8);
        var workers = new List<Pawn>();
        for (int i = 0; i < 6; i++)
        {
            var w = Kit.Worker(ctx, new IntVec3(shop.minX + 1 + i, 0, shop.minZ + 1), WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
            w.skills.GetSkill(SkillDefOf.Crafting).Level = 6;
            workers.Add(w);
        }
        var offer = ColonyQuestOffer.Current;
        var friend = Find.FactionManager.AllFactionsListForReading.Where(f => MakersMarkWorld.CanSpecialise(f) && !f.def.permanentEnemy).OrderByDescending(f => FreeMasters.Of(f).Count()).FirstOrDefault();
        Relate(friend, FactionRelationKind.Neutral);

        {
            var c = ctx.Begin(Canary);
            c.Observe("takers", takers).Observe("ritual def", ritualDef?.defName).Observe("loved def", loved?.defName);
            c.Step(offer != null && MasteryRules.IsEligibleCandidate(workers[0]), "the offer component exists and a colonist can be named");
            if (takers) c.Step(DefDatabase<RitualPatternDef>.GetNamedSilentFail("MakersMark_ProvingPattern") != null && DefDatabase<RitualBehaviorDef>.GetNamedSilentFail("MakersMark_ProvingBehavior") != null, "the ritual's pattern and behaviour are loaded");
            c.Conclude();
        }

        if (!takers)
        {
            var c = ctx.Begin(Absent);
            c.Step(ritualDef == null && DefDatabase<RitualPatternDef>.GetNamedSilentFail("MakersMark_ProvingPattern") == null && DefDatabase<RitualBehaviorDef>.GetNamedSilentFail("MakersMark_ProvingBehavior") == null && DefDatabase<RitualOutcomeEffectDef>.GetNamedSilentFail("MakersMark_ProvingOutcome") == null, "none of the ritual's defs are loaded");
            c.Step(!ProvingRitual.ColonyHoldsLoved() && !ProvingRitualInstaller.Install(), "the colony does not hold Loved and nothing is installed");
            var quest = offer.StartFounding(workers[0], category);
            FinishGoals(quest, workers[0], item);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            c.Step(visit.state == JudgeVisitState.Visiting && !visit.DescriptionPart.Contains("proving"), "the visit stage works and its text does not mention the ritual");
            c.Step(ProvingRitual.CantHoldReason() != null, "the ritual cannot be held");
            c.Conclude();
            foreach (var id in new[] { Needs, Installed, Alternative, Chances, Held, Success, Failure })
                ctx.Begin(id).NotApplicable("Makers and Takers is not loaded");
            yield return Wait.Reload();
            yield break;
        }

        ctx.Begin(Absent).NotApplicable("Makers and Takers is loaded");

        var plainIdeo = MakeIdeo(meme, loved, false);
        var lovedIdeo = MakeIdeo(meme, loved, true);

        {
            var c = ctx.Begin(Needs);
            Faction.OfPlayer.ideos.SetPrimary(plainIdeo);
            c.Step(!ProvingRitual.ColonyHoldsLoved(), "a primary ideoligion without Loved does not count");
            c.Step(!ProvingRitualInstaller.Install() && RitualOf(plainIdeo) == null, "no ritual is added to it");
            c.Step(ProvingRitual.CantHoldReason() != null, "the ritual cannot be held");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Installed);
            Faction.OfPlayer.ideos.SetPrimary(lovedIdeo);
            c.Step(ProvingRitual.ColonyHoldsLoved(), "the primary ideoligion holds Self-made Loved");
            c.Step(ProvingRitualInstaller.Install(), "the ritual is added");
            var ritual = RitualOf(lovedIdeo);
            c.Step(ritual != null && ritual.behavior != null && ritual.outcomeEffect != null && ritual.sourcePattern?.defName == "MakersMark_ProvingPattern", "the ritual precept is filled from its pattern");
            c.Step(!ProvingRitualInstaller.Install() && lovedIdeo.PreceptsListForReading.Count(p => p.def == ritualDef) == 1, "adding again changes nothing");
            c.Step(RitualOf(plainIdeo) == null, "the other ideoligion has none");
            c.Conclude();
        }

        var ritualPrecept = RitualOf(lovedIdeo);
        var spot = ThingMaker.MakeThing(ThingDefOf.RitualSpot);
        GenSpawn.Spawn(spot, new IntVec3(shop.CenterCell.x, 0, shop.minZ + 5), Find.CurrentMap);
        foreach (var w in workers) w.ideo.SetIdeo(lovedIdeo);

        Quest first = null;
        QuestPart_JudgeVisit stage = null;
        {
            var c = ctx.Begin(Alternative);
            first = offer.StartFounding(workers[0], category);
            stage = PartOf<QuestPart_JudgeVisit>(first);
            var goals = PartOf<QuestPart_CraftingGoals>(first);
            c.Step(!stage.RitualOpen && ProvingRitual.CantHoldReason() != null, "before the goals are met the ritual cannot be held");
            FinishGoals(first, workers[0], item);
            c.Step(stage.state == JudgeVisitState.Visiting, "the goals are met and a judge comes");
            c.Step(stage.RitualOpen && ProvingRitual.CantHoldReason() == null, "the ritual can be held beside the visit");
            c.Step(stage.DescriptionPart.Contains("proving ritual"), "the quest text offers the ritual");
            var role = ritualPrecept.behavior.def.roles.First(r => r.id == "candidate");
            var target = new TargetInfo(spot);
            c.Step(role.AppliesToPawn(workers[0], out _, target, null, null, ritualPrecept, skipReason: true), "the candidate can fill the candidate role");
            c.Step(!role.AppliesToPawn(workers[1], out _, target, null, null, ritualPrecept, skipReason: true), "another colonist cannot");
            c.Step(ritualPrecept.behavior.CanStartRitualNow(target, ritualPrecept, workers[0]) == null, "the ritual can start for the candidate at the spot");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Chances);
            var outcome = ritualPrecept.outcomeEffect as RitualOutcomeEffectWorker_Proving;
            if (!Kit.Require(ctx, Chances, (outcome != null, "the ritual's outcome worker is ours"))) yield break;
            var success = outcome.def.outcomeChances.First(o => o.Positive);
            float low = outcome.GetOutcomeChanceAtQuality(null, success, 0.1f), mid = outcome.GetOutcomeChanceAtQuality(null, success, 0.4f), high = outcome.GetOutcomeChanceAtQuality(null, success, 1f);
            c.Observe("at quality 10%", low).Observe("at quality 40%", mid).Observe("at quality 100%", high);
            c.Step(low > 0.27f && low < 0.31f, "about 29% at the lowest quality");
            c.Step(mid > 0.60f && mid < 0.63f, "about 62% at 40% quality");
            c.Step(high > 0.79f && high < 0.81f, "about 80% at the highest quality");
            c.Step(low < mid && mid < high, "the chance rises with quality");
            c.Conclude();
        }

        // Hold the ritual for real: the candidate presents the work before the others, at the spot.
        var assignments = new RitualRoleAssignments(ritualPrecept, new TargetInfo(spot));
        {
            var c = ctx.Begin(Held);
            var colonists = workers.ToList();
            assignments.Setup(colonists, new List<Pawn>(), null, new List<Pawn> { workers[0] }, workers[0]);
            c.Step(assignments.TryAssign(workers[0], ritualPrecept.behavior.def.roles.First(r => r.id == "candidate"), out _), "the candidate takes the candidate role");
            foreach (var w in workers.Skip(1)) assignments.TryAssignSpectate(w);
            c.Observe("assigned", assignments.AssignedPawns("candidate").FirstOrDefault()?.LabelShort);
            if (!Kit.Require(ctx, Held, (assignments.AssignedPawns("candidate").FirstOrDefault() == workers[0], "the candidate holds the candidate role"))) yield break;
            ritualPrecept.behavior.TryExecuteOn(new TargetInfo(spot), workers[0], ritualPrecept, null, assignments, playerForced: true);
            var lord = workers[0].GetLord();
            c.Step(lord?.LordJob is LordJob_Ritual, "the candidate is under a ritual lord");
            var wait = Wait.Until(() => stage.state != JudgeVisitState.Visiting || workers[0].GetLord() == null, 9000);
            yield return wait;
            c.Observe("state", stage.state).Observe("blocked until", stage.ritualBlockedUntilTick);
            c.Step(!wait.TimedOut, "the ritual reached a verdict or ended");
            if (stage.state == JudgeVisitState.Done)
                c.Step(first.State == QuestState.Ongoing && ColonyTraditions.IsColonyMaster(workers[0]), "the colony found the work worthy: the stage is done and the candidate is a master");
            else
                c.Step(stage.state == JudgeVisitState.Waiting && stage.retryAtTick - Find.TickManager.TicksGame <= QuestPart_JudgeVisit.RetryTicks && stage.ritualBlockedUntilTick == stage.retryAtTick, "the colony found the work lacking: the stage waits and the ritual is blocked");
            c.Conclude();
            ClosePicker();
        }

        // The two verdicts again by direct resolution, so both branches are proved whichever way the held ritual went.
        {
            var c = ctx.Begin(Success);
            var quest = offer.StartFounding(workers[1], category);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            FinishGoals(quest, workers[1], item);
            c.Step(visit.RitualOpen, "the stage is open for the ritual");
            visit.ResolveRitual(true);
            c.Step(visit.state == JudgeVisitState.Done, "a successful ritual completes the stage");
            c.Step(ColonyTraditions.IsColonyMaster(workers[1]) && PartOf<QuestPart_ChooseSpeciality>(quest).Pending && Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>(), "the candidate is a master and the picker is open, as after a satisfied judge");
            c.Step(!visit.RitualOpen, "the ritual is no longer open");
            ClosePicker();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Failure);
            var quest = offer.StartFounding(workers[2], category);
            var visit = PartOf<QuestPart_JudgeVisit>(quest);
            var goals = PartOf<QuestPart_CraftingGoals>(quest);
            FinishGoals(quest, workers[2], item);
            var judge = visit.judge;
            int now = Find.TickManager.TicksGame;
            visit.ResolveRitual(false);
            c.Step(visit.state == JudgeVisitState.Waiting && visit.retryAtTick - now == QuestPart_JudgeVisit.RetryTicks, "a failed ritual waits 15 days, the same as a failed visit");
            c.Step(goals.AllMet && quest.State == QuestState.Ongoing && !ColonyTraditions.IsColonyMaster(workers[2]), "the goals are kept, the quest still runs and no trait is granted");
            c.Step(!visit.RitualOpen && ProvingRitual.StageFor(workers[2]) == null, "the ritual cannot be held again during the cooldown");
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Waiting, "the stage keeps waiting");
            SeeOffJudge(visit);
            visit.retryAtTick = now;
            visit.ritualBlockedUntilTick = now;
            visit.Review();
            c.Step(visit.state == JudgeVisitState.Visiting && visit.judge != null && visit.judge.Spawned && visit.RitualOpen, "after the cooldown a new judge comes and the ritual is open again");
            visit.ResolveRitual(false);
            ctx.Remember("failed", workers[2].thingIDNumber.ToString());
            c.Conclude();
        }

        yield return Wait.Reload();
    }
}
