using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorldDevTests;
using Verse;
using Verse.AI;

namespace MakersMark.DevTests;

// Lost tradition fragments and their study. A fragment names its tradition and number and cannot be damaged, burned or sold.
// With all three on the map a researcher studies them at a research bench, faster at the hi-tech bench; finishing teaches the
// tradition. Fragments on the map and a study in progress survive a save.
public sealed class LostFragmentsBatch : Batch
{
    private const string P = "makersmark.lostfragments.";
    private const string Canary = P + "canary", Protected = P + "cannot-be-damaged-burned-or-sold", Label = P + "names-its-tradition-and-number-and-colony-holds-count",
        Gate = P + "study-needs-all-three-at-a-bench", Rate = P + "hi-tech-bench-studies-faster", Reload = P + "reload-keeps-fragments-and-progress",
        Finish = P + "finishing-the-study-teaches-the-tradition";

    public override string Id => "makersmark-lostfragments";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the fragment def, the work giver, the job and both research benches' study times are loaded, the hi-tech bench shorter"),
        new PlannedCase(Protected, Levels.Mechanical, "a fragment takes no damage from a bomb or fire, has no flammability or deterioration, and cannot be sold by the player but can be sold by a trader"),
        new PlannedCase(Label, Levels.Mechanical, "a fragment's label names its tradition and number, and the colony's held numbers read back as the ones on its map"),
        new PlannedCase(Gate, Levels.Mechanical, "with two fragments neither bench offers the study, with all three both do, and one tradition's fragments do not unlock another's"),
        new PlannedCase(Rate, Levels.PlayerWorkflow, "one researcher with the same fragments makes more study progress per tick at the hi-tech bench than at the simple one"),
        new PlannedCase(Reload, Levels.Mechanical, "after save and load the fragments are on the map as they were and the study progress made is kept"),
        new PlannedCase(Finish, Levels.PlayerWorkflow, "a researcher finishes the study, the colony knows the tradition and can reforge with it, and the study is no longer offered"),
    };

    private static LostFragment Spawn(Map map, LostTraditionDef def, int number, IntVec3 cell)
    {
        var fragment = LostFragments.Make(def, number);
        GenSpawn.Spawn(fragment, cell, map);
        return fragment;
    }

    private static Thing ById(Map map, string id) => map.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber.ToString() == id);

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        // These cases follow a three-fragment chain, whatever the XML gives each tradition; chain lengths have their own batch.
        LostFragmentCounts.SetAll(3);
        var colony = ColonyTraditions.Current;
        var lost = LostTraditions.Current;
        var map = ctx.Map;
        var fragmentDef = LostFragmentDefOf.MakersMark_LostFragment;
        var simpleDef = DefDatabase<ThingDef>.GetNamedSilentFail("SimpleResearchBench");
        var hiTechDef = DefDatabase<ThingDef>.GetNamedSilentFail("HiTechResearchBench");
        var giver = new WorkGiver_StudyFragments();

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            if (!Kit.Require(ctx, Reload, (lost != null && colony != null, "the components are on the loaded world"))) yield break;
            var a = lost.Drawn.First(t => t.lostDefName == ctx.Recall("traditionA"));
            var found = Fixtures.AllOf(map, fragmentDef).OfType<LostFragment>().Where(f => f.TraditionDefName == a.lostDefName).OrderBy(f => f.Number).ToList();
            c.Observe("numbers", string.Join(",", found.Select(f => f.Number)));
            c.Step(found.Select(f => f.Number).SequenceEqual(new[] { 1, 2, 3 }), "the three fragments are on the map with their numbers");
            c.Step(found.All(f => f.TraditionDef != null && f.Label.Contains(" of 3")), "each still names its tradition and number");
            float saved = LostStudies.Current.ProgressOf(a);
            c.Observe("progress before", ctx.Recall("progress")).Observe("progress after", saved.ToString("R"));
            c.Step(saved > 0f && saved.ToString("R") == ctx.Recall("progress"), "the study progress made before the save is still there");
            c.Conclude();

            // Finish with a tiny study length, and put the length back after.
            var f = ctx.Begin(Finish);
            var hiTechB = (Building_ResearchBench)ById(map, ctx.Recall("hiTech"));
            var simpleB = (Building_ResearchBench)ById(map, ctx.Recall("simple"));
            if (!Kit.Require(ctx, Finish, (hiTechB != null && simpleB != null, "both benches are on the loaded map"))) yield break;
            var ext = hiTechDef.GetModExtension<LostStudyBench>();
            var extSimple = simpleDef.GetModExtension<LostStudyBench>();
            float original = ext.studyHours, originalSimple = extSimple.studyHours;
            ext.studyHours = extSimple.studyHours = 0.2f;
            Pawn researcher;
            try
            {
                Kit.HoldPower(ctx, hiTechB, true);
                researcher = Kit.Worker(ctx, hiTechB.InteractionCell + new IntVec3(0, 0, 2), WorkTypeDefOf.Research, SkillDefOf.Intellectual);
                f.Step(!colony.Knows(a), "the colony does not know the tradition before the study ends");
                var done = Wait.Until(() => colony.Knows(a), 3000);
                yield return done;
                f.Step(!done.TimedOut && colony.Knows(a), "the researcher finished the study and the colony knows the tradition");
            }
            finally
            {
                ext.studyHours = original;
                extSimple.studyHours = originalSimple;
            }
            f.Step(LostStudies.Current.ProgressOf(a) == 0f, "the finished study's progress is cleared");
            var gear = Gear(a.category).FirstOrDefault();
            if (gear != null)
            {
                var item = ThingMaker.MakeThing(gear, gear.MadeFromStuff ? GenStuff.DefaultStuffFor(gear) : null);
                f.Step(colony.KnownFor(gear).Any(t => t.SameAs(a)) && Reforging.Check(item, colony.Known.First(t => t.SameAs(a)), -1).Accepted, "colony masters can reforge gear with it");
            }
            f.Step(!giver.HasJobOnThing(researcher, hiTechB) && LostStudies.NextToStudy(map) == null, "the study is not offered again for a tradition the colony knows");
            f.Conclude();
            yield break;
        }

        {
            var c = ctx.Begin(Canary);
            c.Step(fragmentDef != null && typeof(LostFragment).IsAssignableFrom(fragmentDef.thingClass), "the fragment def is loaded with its class");
            c.Step(DefDatabase<WorkGiverDef>.GetNamedSilentFail("MakersMark_StudyFragments") != null && LostFragmentDefOf.MakersMark_StudyFragments_Job != null, "the work giver and job are loaded");
            var simpleExt = simpleDef?.GetModExtension<LostStudyBench>();
            var hiTechExt = hiTechDef?.GetModExtension<LostStudyBench>();
            c.Step(simpleExt != null && hiTechExt != null, "both research benches carry the study extension");
            if (simpleExt == null || hiTechExt == null) yield break;
            c.Observe("hours", simpleExt.studyHours + " at the simple bench, " + hiTechExt.studyHours + " at the hi-tech bench");
            c.Step(hiTechExt.studyHours < simpleExt.studyHours && hiTechExt.studyHours > 0f, "the hi-tech bench's study is shorter");
            c.Step(lost != null && lost.Drawn.Count >= 2 && lost.Drawn.All(t => t.Lost != null), "the world drew at least two lost traditions");
            if (lost == null || lost.Drawn.Count < 2) yield break;
            c.Conclude();
        }

        var traditionA = lost.Drawn[0];
        var traditionB = lost.Drawn[1];
        var defA = traditionA.Lost;
        var defB = traditionB.Lost;
        var area = Kit.Area(ctx, 14, 9);
        var near = area.CenterCell;

        {
            var c = ctx.Begin(Protected);
            var fragment = Spawn(map, defA, 1, near);
            float hp = fragment.HitPoints;
            fragment.TakeDamage(new DamageInfo(DamageDefOf.Bomb, 500f));
            fragment.TakeDamage(new DamageInfo(DamageDefOf.Flame, 500f));
            c.Step(fragment.Spawned && !fragment.Destroyed && fragment.HitPoints == hp, "a bomb and fire leave the fragment whole");
            c.Step(fragment.GetStatValue(StatDefOf.Flammability) == 0f && fragment.GetStatValue(StatDefOf.DeteriorationRate) == 0f, "it has no flammability and does not deteriorate");
            c.Step(!fragmentDef.useHitPoints, "the def has no hit points to lose");
            c.Step(!TradeUtility.EverPlayerSellable(fragmentDef), "the player cannot sell it");
            c.Step(fragmentDef.tradeability.TraderCanSell(), "a trader may sell it to the player");
            fragment.DeSpawn();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Label);
            var two = Spawn(map, defA, 2, near + new IntVec3(1, 0, 0));
            var three = Spawn(map, defA, 3, near + new IntVec3(2, 0, 0));
            c.Observe("label", two.LabelCap);
            c.Step(two.Label.Contains(defA.LabelCap) && two.Label.Contains("fragment 2 of 3"), "the label names the tradition and the number");
            c.Step(LostFragments.HeldNumbers(defA).SequenceEqual(new[] { 2, 3 }) && !LostFragments.ColonyHoldsAll(defA), "the colony holds numbers 2 and 3, not all three");
            c.Step(LostFragments.Of(defA).Count == 2 && LostFragments.Of(defB).Count == 0, "all fragments of a tradition are found by it");
            three.DeSpawn();
            two.DeSpawn();
            c.Conclude();
        }

        var simple = (Building_ResearchBench)Kit.Place(ctx, simpleDef, area.CenterCell + new IntVec3(-5, 0, 3), Rot4.North, null);
        var hiTech = (Building_ResearchBench)Kit.Place(ctx, hiTechDef, area.CenterCell + new IntVec3(4, 0, 3), Rot4.North, null);
        Kit.HoldPower(ctx, hiTech, true);
        Pawn pawn = null;
        {
            var c = ctx.Begin(Gate);
            pawn = Kit.Worker(ctx, near + new IntVec3(0, 0, -3), WorkTypeDefOf.Research, SkillDefOf.Intellectual);
            // Held still until the readings are taken, so the pawn's own work does not start the study first.
            pawn.workSettings.SetPriority(WorkTypeDefOf.Research, 0);
            var f1 = Spawn(map, defA, 1, near);
            var f2 = Spawn(map, defA, 2, near + new IntVec3(1, 0, 0));
            c.Step(!giver.HasJobOnThing(pawn, simple) && !giver.HasJobOnThing(pawn, hiTech), "two fragments of one tradition: neither bench offers the study");
            var f3 = Spawn(map, defA, 3, near + new IntVec3(2, 0, 0));
            c.Step(giver.HasJobOnThing(pawn, simple) && giver.HasJobOnThing(pawn, hiTech), "all three: both benches offer the study");
            c.Step(giver.JobOnThing(pawn, simple)?.def == LostFragmentDefOf.MakersMark_StudyFragments_Job, "the job is the study");
            f3.DeSpawn();
            var other = Spawn(map, defB, 3, near + new IntVec3(3, 0, 0));
            c.Step(!giver.HasJobOnThing(pawn, simple), "two of one tradition and one of another do not make a set");
            other.DeSpawn();
            GenSpawn.Spawn(f3, near + new IntVec3(2, 0, 0), map);
            c.Step(giver.HasJobOnThing(pawn, simple), "the third back again, the study is offered");
            c.Conclude();
        }

        // The same researcher at each bench in turn: the other is forbidden. Progress per tick is the study's pace.
        {
            var c = ctx.Begin(Rate);
            LostStudies.Current.Advance(traditionA, 0f);
            Kit.HoldPower(ctx, hiTech, false);
            pawn.workSettings.SetPriority(WorkTypeDefOf.Research, 1);
            var started = Wait.Until(() => LostStudies.Current.ProgressOf(traditionA) > 0f, 2500);
            yield return started;
            c.Step(!started.TimedOut, "the researcher started the study at the simple bench");
            float s0 = LostStudies.Current.ProgressOf(traditionA);
            yield return Wait.Ticks(600);
            float simpleGain = LostStudies.Current.ProgressOf(traditionA) - s0;

            Kit.HoldPower(ctx, hiTech, true);
            var simplePos = simple.Position;
            simple.DeSpawn();
            float mark = LostStudies.Current.ProgressOf(traditionA);
            yield return Wait.Ticks(20);
            var moved = Wait.Until(() => pawn.CurJobDef == LostFragmentDefOf.MakersMark_StudyFragments_Job && pawn.Position.DistanceTo(hiTech.InteractionCell) < 2f
                && LostStudies.Current.ProgressOf(traditionA) > mark, 2500);
            yield return moved;
            c.Step(!moved.TimedOut, "the researcher moved to the hi-tech bench and went on with the study");
            float h0 = LostStudies.Current.ProgressOf(traditionA);
            yield return Wait.Ticks(600);
            float hiTechGain = LostStudies.Current.ProgressOf(traditionA) - h0;
            GenSpawn.Spawn(simple, simplePos, map, Rot4.North);
            c.Observe("gain per 600 ticks", "simple " + simpleGain.ToString("0.00000") + ", hi-tech " + hiTechGain.ToString("0.00000"));
            c.Step(simpleGain > 0f && hiTechGain > simpleGain * 1.5f, "the hi-tech bench made clearly more progress in the same time");
            c.Conclude();
        }

        {
            // Pause the study so the saved progress is the one remembered.
            pawn.workSettings.SetPriority(WorkTypeDefOf.Research, 0);
            pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            yield return Wait.Ticks(5);
            float progress = LostStudies.Current.ProgressOf(traditionA);
            ctx.Remember("progress", progress.ToString("R"));
            ctx.Remember("traditionA", traditionA.lostDefName);
            ctx.Remember("simple", simple.thingIDNumber.ToString());
            ctx.Remember("hiTech", hiTech.thingIDNumber.ToString());
        }
        yield return Wait.Reload();
    }

    private static IEnumerable<ThingDef> Gear(GearCategory category) =>
        GearClassifier.DefsIn(category).Where(d => GearClassifier.TakesTags(d) && typeof(ThingWithComps).IsAssignableFrom(d.thingClass));
}
