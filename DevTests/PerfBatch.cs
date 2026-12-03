using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Ticket 11: what Maker's Mark adds to generating a big raid. (Stat calculations for a tagged colony are perf.tagged-colony-stats in
// the stacking batch; the shared `perf` batch measures the tick.)
public sealed class PerfBatch : Batch
{
    public const string Raid = "perf.raid-60-pawns";

    // Measured on the dev machine before this was set (2026-12-03, three seeds, the same seeded raid each round): a raid of 67 to 74
    // pawns takes 20 to 24 ms to generate and the mod added 1 to 3 ms (mostly the master redress, the rest tagging and the seal
    // postfix). The budget is 15 ms: five times the worst, so timing noise and slower machines pass, and still under the generation
    // cost it rides on.
    private const double PerfBudgetMs = 15;

    public override string Id => "makersmark-perf";
    public override int SegmentCount => 1;
    public override int MapSize => 100;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Raid, Levels.Mechanical, $"generating a raid of 60 pawns from a hostile specialist faction, with its gear tagged, a master redressed and a seal carried, adds under {PerfBudgetMs} ms"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        var map = ctx.Map;
        var c = ctx.Begin(Raid);
        var raider = Find.FactionManager.AllFactionsListForReading
            .Where(f => !f.IsPlayer && !f.Hidden && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && world.SpecialtyOf(f) != null)
            .OrderByDescending(f => f.def.techLevel).FirstOrDefault();
        if (!Kit.Require(ctx, Raid, (raider != null, "a hostile humanlike specialist faction exists")))
            yield break;

        float groupChance = MasterRoster.GroupChance;
        var props = SealSources.Props;
        float masterCarry = props?.hostileMasterCarryChance ?? 0f, leaderCarry = props?.hostileLeaderCarryChance ?? 0f;
        var data = world.Get(raider);
        var specialty = data.specialty;
        int pawns = 0;
        try
        {
            // The mod's rates at their most expensive: a master drawn into every group, a seal on every master and leader.
            MasterRoster.GroupChance = 1f;
            if (props != null) { props.hostileMasterCarryChance = 1f; props.hostileLeaderCarryChance = 1f; }

            void OneRaid()
            {
                var made = new List<Pawn>();
                // The same raid every round, so the rounds differ only by what the mod adds.
                Rand.PushState(20261203);
                try
                {
                while (made.Count < 60)
                    made.AddRange(PawnGroupMakerUtility.GeneratePawns(
                        new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = map.Tile, faction = raider, points = 2500, generateFightersOnly = true, inhabitants = false }, false));
                }
                finally { Rand.PopState(); }
                pawns = made.Count;
                foreach (var p in made.ToList())
                    if (!world.IsRosterMaster(p)) Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Discard);
                    else Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Decide);
            }

            // Patches on the generation path.
            double patches = 0;
            foreach (var original in new[]
                {
                    AccessTools.Method(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) }),
                    AccessTools.Method(typeof(PawnGroupKindWorker), nameof(PawnGroupKindWorker.GeneratePawns), new[] { typeof(PawnGroupMakerParms), typeof(PawnGroupMaker), typeof(bool) }),
                })
            {
                var cost = PerfTiming.PatchCost(original, OneRaid, calls: 2);
                c.Observe(original.Name + " patches add (ms)", cost.AddedMsPerCall);
                patches += cost.AddedMsPerCall;
            }

            // Tagging and crediting ride Maker Record's stamp hook: compare the same raid with and without the specialty.
            double with = PerfTiming.MsPerCall(OneRaid, 2);
            data.specialty = null;
            double without = PerfTiming.MsPerCall(OneRaid, 2);
            data.specialty = specialty;
            double added = patches + System.Math.Max(0, with - without);
            c.Observe("pawnsPerRaid", pawns).Observe("raidWithSpecialtyMs", with).Observe("raidWithoutSpecialtyMs", without).Observe("patchesMs", patches).Observe("addedMs", added)
                .Observe("situation", "one raid of 60 or more pawns from a hostile specialist faction");
            c.Expect("addedMs", $"< {PerfBudgetMs}");
            c.Check(added < PerfBudgetMs, $"Maker's Mark adds {added:F2} ms to a raid, over the {PerfBudgetMs} ms budget");
        }
        finally
        {
            data.specialty = specialty;
            MasterRoster.GroupChance = groupChance;
            if (props != null) { props.hostileMasterCarryChance = masterCarry; props.hostileLeaderCarryChance = leaderCarry; }
        }
    }
}
