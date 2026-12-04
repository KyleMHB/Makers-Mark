using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace MakersMark;

/// <summary>
/// Hands a colony master the gear marked for reforging, when a seal of the faction, the materials and a ready bench are all in
/// reach. Only masters get the job.
/// </summary>
public class WorkGiver_Reforge : WorkGiver_Scanner
{
    public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn) =>
        pawn.Map.designationManager.SpawnedDesignationsOfDef(MakersMarkSealDefOf.MakersMark_Reforge).Select(d => d.target.Thing);

    public override bool ShouldSkip(Pawn pawn, bool forced = false) =>
        !ColonyTraditions.IsColonyMaster(pawn) || !pawn.Map.designationManager.AnySpawnedDesignationOfDef(MakersMarkSealDefOf.MakersMark_Reforge);

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) => JobOnThing(pawn, t, forced) != null;

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!ColonyTraditions.IsColonyMaster(pawn) || t.IsForbidden(pawn) || !pawn.CanReserve(t, 1, -1, null, forced)) return null;
        var order = ReforgeOrders.Current?.OrderFor(t);
        if (order == null) return null;
        var map = pawn.Map;

        // One pick per job: the first that can go on now and has a seal in reach, or needs none (the colony's own tradition).
        // A pick still waiting for its seal does not hold up the rest.
        Thing seal = null;
        bool found = false;
        foreach (var pick in order.picks)
        {
            if (!Reforging.Check(t, pick.tradition, pick.slot).Accepted) continue;
            if (!pick.tradition.NeedsSeal && !pick.tradition.NeedsRelicPart) { found = true; break; }
            // A lost tradition takes a relic part where a faction's takes its seal; the part rides in the same queue slot.
            bool relic = pick.tradition.NeedsRelicPart;
            var supplyDef = relic ? MakersMarkRelicDefOf.MakersMark_RelicPart : MakersMarkSealDefOf.MakersMark_Seal;
            if (supplyDef == null) continue;
            seal = GenClosest.ClosestThingReachable(t.Position, map, ThingRequest.ForDef(supplyDef), PathEndMode.Touch,
                TraverseParms.For(pawn), 9999f, s => (relic || FactionSeals.IsSealOf(s, pick.tradition.factionLoadId)) && !s.IsForbidden(pawn) && pawn.CanReserve(s));
            if (seal != null) { found = true; break; }
        }
        if (!found) return null;

        var cost = Reforging.Cost(t);
        var stacks = new List<Thing>();
        int have = 0;
        foreach (var stack in map.listerThings.ThingsOfDef(cost.thingDef).OrderBy(s => s.Position.DistanceToSquared(t.Position)))
        {
            if (stack.IsForbidden(pawn) || !pawn.CanReserve(stack) || !pawn.CanReach(stack, PathEndMode.Touch, Danger.Deadly)) continue;
            stacks.Add(stack);
            have += stack.stackCount;
            if (have >= cost.count) break;
        }
        if (have < cost.count) return null;

        Thing bench = GenClosest.ClosestThingReachable(t.Position, map, ThingRequest.ForGroup(ThingRequestGroup.PotentialBillGiver), PathEndMode.InteractionCell,
            TraverseParms.For(pawn), 9999f, b => Reforging.BenchReady(b, t) && !b.IsForbidden(pawn) && pawn.CanReserve(b));
        if (bench == null || !pawn.CanReach(t, PathEndMode.Touch, Danger.Deadly)) return null;

        var job = JobMaker.MakeJob(MakersMarkSealDefOf.MakersMark_Reforge_Job, t, null, bench);
        job.targetQueueB = new List<LocalTargetInfo>();
        job.countQueue = new List<int>();
        if (seal != null)
        {
            job.targetQueueB.Add(seal);
            job.countQueue.Add(1);
        }
        int left = cost.count;
        foreach (var stack in stacks)
        {
            int take = System.Math.Min(left, stack.stackCount);
            job.targetQueueB.Add(stack);
            job.countQueue.Add(take);
            left -= take;
        }
        return job;
    }
}

/// <summary>
/// Reforge: fetch the seal and materials into the master's pack, take the gear, work at the bench, then apply the tag. If the
/// job is cut short, whatever was fetched is unloaded again and the gear keeps its order.
/// </summary>
public class JobDriver_Reforge : JobDriver
{
    private const TargetIndex ItemIndex = TargetIndex.A, SupplyIndex = TargetIndex.B, BenchIndex = TargetIndex.C;
    private float workLeft;
    private float workTotal;
    private bool finished;

    private Thing Item => job.GetTarget(ItemIndex).Thing;
    private Thing Bench => job.GetTarget(BenchIndex).Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (!pawn.Reserve(job.GetTarget(ItemIndex), job, 1, -1, null, errorOnFailed)) return false;
        if (!pawn.Reserve(job.GetTarget(BenchIndex), job, 1, -1, null, errorOnFailed)) return false;
        pawn.ReserveAsManyAsPossible(job.GetTargetQueue(SupplyIndex), job);
        return true;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(ItemIndex);
        this.FailOn(() => !ColonyTraditions.IsColonyMaster(pawn));
        AddFinishAction(_ =>
        {
            // Not finished: put the fetched seal, materials and gear back down.
            if (!finished && pawn.inventory != null) pawn.inventory.UnloadEverything = true;
        });

        var extract = Toils_JobTransforms.ExtractNextTargetFromQueue(SupplyIndex);
        yield return extract;
        yield return Toils_Goto.GotoThing(SupplyIndex, PathEndMode.Touch).FailOnDespawnedNullOrForbidden(SupplyIndex);
        yield return Toils_Haul.TakeToInventory(SupplyIndex, () => job.count);
        yield return Toils_Jump.JumpIfHaveTargetInQueue(SupplyIndex, extract);

        yield return Toils_Goto.GotoThing(ItemIndex, PathEndMode.Touch).FailOnDespawnedNullOrForbidden(ItemIndex);
        yield return Toils_Haul.TakeToInventory(ItemIndex, () => 1);

        yield return Toils_Goto.GotoThing(BenchIndex, PathEndMode.InteractionCell).FailOnDespawnedNullOrForbidden(BenchIndex).FailOn(() => !Reforging.BenchReady(Bench, Item));

        var work = new Toil
        {
            initAction = () =>
            {
                workTotal = workLeft = Reforging.WorkFor(Item);
                pawn.pather.StopDead();
            },
            tickIntervalAction = delta =>
            {
                workLeft -= pawn.GetStatValue(StatDefOf.WorkSpeedGlobal) * delta;
                pawn.skills?.Learn(SkillDefOf.Crafting, 0.1f * delta);
                if (workLeft <= 0f) ReadyForNextToil();
            },
            defaultCompleteMode = ToilCompleteMode.Never,
        };
        work.WithProgressBar(BenchIndex, () => workTotal <= 0f ? 1f : 1f - workLeft / workTotal);
        work.FailOnDespawnedNullOrForbidden(BenchIndex).FailOn(() => !Reforging.BenchReady(Bench, Item));
        work.activeSkill = () => SkillDefOf.Crafting;
        yield return work;

        yield return new Toil
        {
            initAction = () =>
            {
                var item = Item;
                finished = Reforging.Complete(pawn, item, Bench);
                if (!finished) return;
                // The gear goes down beside the bench. If picks are left on its order, spawning marks it for the next job.
                pawn.inventory.innerContainer.TryDrop(item, Bench.InteractionCell, Bench.Map, ThingPlaceMode.Near, out _);
            },
            defaultCompleteMode = ToilCompleteMode.Instant,
        };
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref workLeft, "makersMarkWorkLeft");
        Scribe_Values.Look(ref workTotal, "makersMarkWorkTotal");
        Scribe_Values.Look(ref finished, "makersMarkFinished");
    }
}
