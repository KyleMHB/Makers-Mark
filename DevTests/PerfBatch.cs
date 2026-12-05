using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// What Maker's Mark adds to generating a big raid. (Stat calculations for a tagged colony are perf.tagged-colony-stats in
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
        new PlannedCase(StudySearch, Levels.Mechanical, $"{SearchersAtScale} pawns searching for work in one tick, each asking the lost tradition study work giver, with six fragments on the map, costs under {SearchBudgetMs} ms"),
        new PlannedCase(ChainPoll, Levels.Mechanical, $"the lost chain's poll, with three chains and a running quest watching for the second fragment, costs under {ChainPollBudgetMs} ms"),
        new PlannedCase(HolderPoll, Levels.Mechanical, $"the lost chain's poll, with every drawn tradition's third fragment held by a settlement whose stock has it, costs under {ChainPollBudgetMs} ms"),
        new PlannedCase(VisitorsLeave, Levels.Mechanical, $"{VisitorsAtScale} visitors walking off the map while a founding quest is running: Maker's Mark's patches on Pawn.ExitMap (the judge walking off and a freed master going home) add under {ExitBudgetMs} ms"),
    };

    public const string VisitorsLeave = "perf.visitors-leave";
    public const string StudySearch = "perf.fragment-study-job-search";
    public const string ChainPoll = "perf.lost-chain-poll";
    public const string HolderPoll = "perf.lost-holder-poll";

    // Polled once every 250 ticks, so one poll is spread over a few seconds of play; 1 ms is a small share of a frame.
    private const double ChainPollBudgetMs = 1;

    // The study work giver asks "can any lost tradition be studied on this map" for every pawn that looks for work, and the answer
    // is read from the map once per tick. 40 colonists each searching in the same tick is the worst a tick holds; the map holds the
    // three fragments of two traditions.
    private const int SearchersAtScale = 40;
    private const double SearchBudgetMs = 1;

    // The judge prefix runs for every pawn leaving a map, and does its quest lookup for each one in a visiting lord. 60 is a large
    // visitor or trader group leaving at once; leaving is spread over many ticks in play, so this total is the worst it adds.
    // Measured on the dev machine before this was set (2026-12-04, seed 1): all three patches on ExitMap add 0.012 ms a call,
    // 0.72 ms for 60 visitors. The budget is 2 ms: about three times that, for timing noise, and still a fraction of one frame.
    private const int VisitorsAtScale = 60;
    private const double ExitBudgetMs = 2;

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        // These cases follow a three-fragment chain, whatever the XML gives each tradition; chain lengths have their own batch.
        LostFragmentCounts.SetAll(3);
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

        foreach (var wait in TimeVisitorsLeaving(ctx)) yield return wait;
        foreach (var wait in TimeStudySearch(ctx)) yield return wait;
        foreach (var wait in TimeChainPoll(ctx)) yield return wait;
        foreach (var wait in TimeHolderPoll(ctx)) yield return wait;
    }

    // At the third fragment's step the poll checks each chain's holder is still standing and whether the colony has the fragment.
    // Every drawn tradition (two to four) at that step, each holder's stock made with its copy: the most the poll does per chain.
    private static IEnumerable<Wait> TimeHolderPoll(BatchContext ctx)
    {
        yield return Wait.Ticks(1);
        var c = ctx.Begin(HolderPoll);
        var lost = LostTraditions.Current;
        var chains = LostChains.Current;
        if (!Kit.Require(ctx, HolderPoll, (lost != null && lost.Drawn.Count >= 2 && chains != null && LostChains.HolderCandidates().Count > 0, "the world drew lost traditions and has settlements")))
            yield break;
        try
        {
            chains.Clear();
            var list = (List<LostChain>)AccessTools.Field(typeof(LostChains), "chains").GetValue(chains);
            foreach (var def in lost.Drawn.Select(t => t.Lost))
            {
                list.Add(new LostChain { traditionDefName = def.defName, step = ChainStep.Found });
                chains.NoteFound(def, 2);
                // Makes the holder's stock, with its copy, if the reveal found none made.
                _ = chains.Of(def).holder?.trader.StockListForReading;
            }
            int held = chains.Chains.Count(x => x.holder != null && x.waiting != null);
            double ms = PerfTiming.MsPerCall(chains.Poll, 50);
            c.Observe("msPerPoll", ms).Observe("situation", $"{held} of {chains.Chains.Count} chains held by a settlement with the fragment in stock");
            c.Expect("msPerPoll", $"< {ChainPollBudgetMs}");
            c.Check(held == chains.Chains.Count && ms < ChainPollBudgetMs, $"a poll with {held} held chains costs {ms:F3} ms, over the {ChainPollBudgetMs} ms budget or not all held");
        }
        finally
        {
            chains.Clear();
        }
    }

    // The chain's poll runs once every 250 ticks while a chain exists: it checks each placed first fragment and each running
    // quest's watch, which looks for the fragment on every map and caravan. Three chains, one of them found with its quest.
    private static IEnumerable<Wait> TimeChainPoll(BatchContext ctx)
    {
        var map = ctx.Map;
        var c = ctx.Begin(ChainPoll);
        var lost = LostTraditions.Current;
        var chains = LostChains.Current;
        if (!Kit.Require(ctx, ChainPoll, (lost != null && lost.Drawn.Count >= 2 && chains != null, "the world drew two lost traditions")))
            yield break;
        var caskets = new List<Thing>();
        try
        {
            chains.Clear();
            var area = Kit.Area(ctx, 14, 9);
            var drawn = lost.Drawn.Select(t => t.Lost).Take(3).ToList();
            for (int i = 0; i < drawn.Count; i++)
            {
                chains.LastDropTick = -1;
                var fragment = chains.DropFirst();
                var casket = (Building_Casket)ThingMaker.MakeThing(ThingDefOf.AncientCryptosleepCasket);
                GenSpawn.Spawn(casket, area.CenterCell + new IntVec3(i * 2, 0, 0), map);
                caskets.Add(casket);
                if (!casket.TryAcceptThing(fragment)) { c.Check(false, "the casket did not take the fragment"); yield break; }
            }
            // The first chain is found: its quest watches for the second fragment.
            chains.MarkFound(chains.Chains[0]);
            double ms = PerfTiming.MsPerCall(chains.Poll, 50);
            c.Observe("msPerPoll", ms).Observe("situation", $"{chains.Chains.Count} chains, one found with its quest, on a {map.Size.x}x{map.Size.z} map");
            c.Expect("msPerPoll", $"< {ChainPollBudgetMs}");
            c.Check(ms < ChainPollBudgetMs, $"a chain poll costs {ms:F3} ms, over the {ChainPollBudgetMs} ms budget");
        }
        finally
        {
            foreach (var casket in caskets) casket.Destroy();
            chains.Clear();
        }
    }

    // Times the Pawn.ExitMap prefix on its expensive branch: a visitor under LordJob_VisitColony leaving while a founding quest with
    // a visit stage is ongoing, so the quest lookup runs for every call.
    private static IEnumerable<Wait> TimeStudySearch(BatchContext ctx)
    {
        var map = ctx.Map;
        var c = ctx.Begin(StudySearch);
        var lost = LostTraditions.Current;
        if (!Kit.Require(ctx, StudySearch, (lost != null && lost.Drawn.Count >= 2, "the world drew two lost traditions")))
            yield break;
        var pawn = Kit.Worker(ctx, map.Center, WorkTypeDefOf.Research, SkillDefOf.Intellectual);
        pawn.workSettings.SetPriority(WorkTypeDefOf.Research, 0);
        var spawned = new List<Thing>();
        try
        {
            foreach (var tradition in lost.Drawn.Take(2))
                for (int n = 1; n <= tradition.Lost.fragments; n++)
                {
                    var fragment = LostFragments.Make(tradition.Lost, n);
                    GenSpawn.Spawn(fragment, map.Center + new IntVec3(n, 0, 2 + spawned.Count / 3), map);
                    spawned.Add(fragment);
                }
            var giver = new WorkGiver_StudyFragments();
            // One tick's worth: the first search reads the map, the rest use that reading.
            void OneTick()
            {
                LostFragments.Invalidate();
                for (int i = 0; i < SearchersAtScale; i++) giver.ShouldSkip(pawn);
            }
            double ms = PerfTiming.MsPerCall(OneTick, 50);
            c.Observe("msPerTick", ms).Observe("situation", $"{SearchersAtScale} pawns searching in one tick, six fragments on the map");
            c.Expect("msPerTick", $"< {SearchBudgetMs}");
            c.Check(ms < SearchBudgetMs, $"{SearchersAtScale} searches in one tick cost {ms:F3} ms, over the {SearchBudgetMs} ms budget");
        }
        finally
        {
            foreach (var fragment in spawned) if (fragment.Spawned) fragment.DeSpawn();
        }
    }

    private static IEnumerable<Wait> TimeVisitorsLeaving(BatchContext ctx)
    {
        var map = ctx.Map;
        var c = ctx.Begin(VisitorsLeave);
        var guest = Find.FactionManager.AllFactionsListForReading
            .FirstOrDefault(f => !f.IsPlayer && !f.Hidden && !f.defeated && f.def.humanlikeFaction && !f.def.permanentEnemy);
        bool edgeFound = CellFinder.TryFindRandomEdgeCellWith(cell => cell.Standable(map) && map.reachability.CanReachColony(cell), map, CellFinder.EdgeRoadChance_Neutral, out var edge);
        if (!Kit.Require(ctx, VisitorsLeave, (guest != null, "a faction that can be made neutral exists"), (edgeFound, "a map edge cell reaches the colony")))
            yield break;

        var relation = guest.RelationWith(Faction.OfPlayer).kind;
        var candidate = Kit.Worker(ctx, map.Center, WorkTypeDefOf.Smithing, SkillDefOf.Crafting);
        var quest = ColonyQuestOffer.Current.StartFounding(candidate, MasteryRules.Categories().First());
        var visitor = PawnGenerator.GeneratePawn(new PawnGenerationRequest(guest.RandomPawnKind() ?? PawnKindDefOf.Villager, guest, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
        try
        {
            guest.SetRelation(new FactionRelation { other = Faction.OfPlayer, kind = FactionRelationKind.Neutral });
            if (!Kit.Require(ctx, VisitorsLeave, (quest?.PartOf<QuestPart_JudgeVisit>() != null, "a founding quest with a visit stage is ongoing")))
                yield break;

            // The same visitor arrives, joins a visiting lord and walks off each call, so rounds don't build up pawns.
            void OneLeaves()
            {
                if (Find.WorldPawns.Contains(visitor)) Find.WorldPawns.RemovePawn(visitor);
                GenSpawn.Spawn(visitor, edge, map);
                Verse.AI.Group.LordMaker.MakeNewLord(guest, new LordJob_VisitColony(guest, map.Center, 60000), map, new[] { visitor });
                visitor.ExitMap(false, Rot4.North);
            }

            var original = AccessTools.Method(typeof(Pawn), nameof(Pawn.ExitMap));
            var cost = PerfTiming.PatchCost(original, OneLeaves, calls: 200);
            cost.Report(c, scale: VisitorsAtScale, situation: $"{VisitorsAtScale} visitors leaving while a founding quest runs");
            // A lord left behind by each call would grow the map's lord list and slow later rounds.
            c.Observe("lordsAfter", map.lordManager.lords.Count);
            c.Expect("addedMsAtScale", $"< {ExitBudgetMs}");
            c.Check(cost.AddedMsPerCall * VisitorsAtScale < ExitBudgetMs, $"the ExitMap patches add {cost.AddedMsPerCall * VisitorsAtScale:F3} ms to {VisitorsAtScale} visitors leaving, over the {ExitBudgetMs} ms budget");
        }
        finally
        {
            guest.SetRelation(new FactionRelation { other = Faction.OfPlayer, kind = relation });
            if (visitor.Spawned) visitor.DeSpawn();
            if (Find.WorldPawns.Contains(visitor)) Find.WorldPawns.RemovePawn(visitor);
            Find.WorldPawns.PassToWorld(visitor, PawnDiscardDecideMode.Discard);
            if (quest != null && quest.State == QuestState.Ongoing) quest.End(QuestEndOutcome.Unknown, sendLetter: false);
        }
    }
}
