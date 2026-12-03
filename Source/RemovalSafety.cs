using HarmonyLib;
using Verse;
using Verse.AI;

namespace MakersMark;

/// <summary>
/// A save with Maker's Mark removed must still load. A pawn saved mid-way through one of our jobs would reload with a job whose
/// def and driver class are gone: the pawn fails to spawn and the colony loses them (and whatever is in their pack). So every
/// save first ends our jobs (on every map pawn, before the map writes its reservations); the order or designation behind a reforge stays, and the pawn takes the work up again.
/// </summary>
[HarmonyPatch(typeof(Map), nameof(Map.ExposeData))]
public static class Patch_Map_ExposeData_EndOurJobs
{
    // At the map, not each pawn's job tracker: the map saves its reservations before its pawns, and a reservation whose job was
    // ended later would load as "reservation with null job".
    public static void Prefix(Map __instance)
    {
        if (Scribe.mode != LoadSaveMode.Saving) return;
        foreach (var pawn in __instance.mapPawns.AllPawnsSpawned)
        {
            var tracker = pawn.jobs;
            if (tracker == null) continue;
            var queue = tracker.jobQueue;
            for (int i = queue.Count - 1; i >= 0; i--)
                if (IsOurs(queue[i].job)) queue.Extract(queue[i].job);
            if (IsOurs(tracker.curJob)) tracker.EndCurrentJob(JobCondition.InterruptForced, false, false);
        }
    }

    private static bool IsOurs(Job job) => job?.def != null && job.def.defName.StartsWith("MakersMark_");
}
