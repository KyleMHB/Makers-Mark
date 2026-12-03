using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Ticket 04: master rosters built at world generation, credited on specialty gear, kept through world-pawn cleanup and saves,
// and drawn into their faction's raids and caravans.
public sealed class RostersBatch : Batch
{
    private const string P = "makersmark.rosters.";
    private const string Canary = P + "canary", Built = P + "world-gen-rosters", Credit = P + "specialty-gear-credits-master",
        Groups = P + "masters-in-raids-and-caravans", Cleanup = P + "cleanup-keeps-masters", Before = P + "before-save",
        After = P + "reload-and-cleanup-keep-rosters";

    private const int GcPasses = 3;

    public override string Id => "makersmark-rosters";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the world has at least one specialist faction and the master trait is loaded"),
        new PlannedCase(Built, Levels.Mechanical, "every specialist faction has 1-3 living roster masters with the trait, high Crafting and its tradition; other factions have none"),
        new PlannedCase(Credit, Levels.Mechanical, "a specialist faction's tagged gear in its specialty names one of its roster masters; its other gear and crafted gear do not"),
        new PlannedCase(Groups, Levels.Mechanical, "with the group chance at 1, a raid and a trader caravan of a specialist faction each bring one of its masters"),
        new PlannedCase(Cleanup, Levels.Mechanical, "every master, including one spawned and passed back to the world unpinned, is kept by cleanup and survives three cleanup passes"),
        new PlannedCase(Before, Levels.Mechanical, "rosters are fingerprinted and a credited item is left on the map"),
        new PlannedCase(After, Levels.Mechanical, "after save and load, and three more cleanup passes, rosters match, every master resolves, and the item still names its master"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        if (index == 0)
        {
            yield return Wait.Ticks(2);
            var world = MakersMarkWorld.Current;
            List<Faction> specialists;
            {
                var c = ctx.Begin(Canary);
                c.Step(world != null, "the Maker's Mark world component exists");
                c.Step(MakersMarkTraitDefOf.MakersMark_MasterCraftsman != null, "the master craftsman trait is loaded");
                if (world == null) yield break;
                specialists = Specialists(world);
                c.Observe("specialists", string.Join(", ", specialists.Select(f => f.Name + " (" + world.SpecialtyOf(f).category + ")")));
                c.Step(specialists.Count > 0, "the generated world has a specialist faction");
                if (specialists.Count == 0) yield break;
                c.Conclude();
            }

            {
                var c = ctx.Begin(Built);
                var trait = MakersMarkTraitDefOf.MakersMark_MasterCraftsman;
                int masters = 0, problems = 0;
                foreach (var faction in Find.FactionManager.AllFactionsListForReading)
                {
                    var roster = world.MastersOf(faction);
                    if (!specialists.Contains(faction))
                    {
                        if (roster.Count != 0) { problems++; c.Note(faction.Name + " has no specialty but has masters"); }
                        continue;
                    }
                    c.Observe(faction.Name, string.Join(", ", roster.Select(m => Describe(m.pawn))));
                    if (roster.Count < 1 || roster.Count > 3) { problems++; c.Note(faction.Name + " has " + roster.Count + " masters"); }
                    foreach (var m in roster)
                    {
                        masters++;
                        var p = m.pawn;
                        bool ok = p != null && !p.Dead && !p.Discarded && p.Faction == faction && p.IsWorldPawn() && p.Name != null
                            && p.story.traits.HasTrait(trait) && p.skills.GetSkill(SkillDefOf.Crafting).Level >= MakersMarkWorld.MinCrafting
                            && m.tradition != null && m.tradition.SameAs(world.SpecialtyOf(faction));
                        if (!ok) { problems++; c.Note("bad master of " + faction.Name + ": " + Describe(p)); }
                    }
                }
                c.Observe("masters", masters);
                c.Step(masters > 0 && problems == 0, "every specialist has 1-3 named world-pawn masters with the trait, Crafting at least " + MakersMarkWorld.MinCrafting + " and its tradition, and no other faction has any");
                c.Conclude();
            }

            var specialist = specialists[0];
            var tradition = world.SpecialtyOf(specialist);
            var names = world.MastersOf(specialist).Select(m => m.pawn.Name.ToStringFull).ToList();
            Thing credited = null;
            {
                var c = ctx.Begin(Credit);
                var inSpecialty = GearClassifier.DefsIn(tradition.category).FirstOrDefault(tradition.AppliesTo);
                var outside = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => GearClassifier.TakesTags(d)
                    && GearClassifier.Classify(d) != tradition.category && GearClassifier.AtOrBelow(d, tradition.techLevel));
                c.Observe("faction", specialist.Name).Observe("specialty", tradition.category).Observe("masters", string.Join(", ", names));
                c.Observe("item", inSpecialty?.defName).Observe("other item", outside?.defName);
                if (!Kit.Require(ctx, Credit, (inSpecialty != null, "the specialty has an item at the faction's tech level"))) yield break;

                credited = Make(inSpecialty);
                MakerRecords.Stamp(credited, specialist, null, specialist.Name, null, "Unnamed smith");
                var maker = MakerRecords.Get(credited).MakerName;
                c.Observe("credited maker", maker);
                c.Step(names.Contains(maker), "the faction's gear in its specialty names one of its roster masters");
                var tags = CompMakerTags.Of(credited)?.Tags;
                c.Step(tags != null && tags.Any(t => t.SameAs(tradition)), "and it carries the faction's tradition tag");
                var again = Make(inSpecialty);
                MakerRecords.Stamp(again, specialist, null, specialist.Name, null, "Unnamed smith");
                c.Step(names.Contains(MakerRecords.Get(again).MakerName), "and so does a second item");

                if (outside != null)
                {
                    var other = Make(outside);
                    MakerRecords.Stamp(other, specialist, null, specialist.Name, null, "Unnamed smith");
                    c.Step(MakerRecords.Get(other).MakerName == "Unnamed smith", "gear outside the specialty keeps its own maker");
                }
                var crafted = Make(inSpecialty);
                var plainCrafter = Find.WorldPawns.AllPawnsAlive.FirstOrDefault(p => p.Faction == specialist && !world.IsRosterMaster(p) && p.Name != null);
                if (plainCrafter != null)
                {
                    MakerRecords.Stamp(crafted, specialist, plainCrafter, specialist.Name, null, plainCrafter.Name.ToStringFull);
                    c.Step(MakerRecords.Get(crafted).MakerName == plainCrafter.Name.ToStringFull, "gear a pawn crafted keeps its crafter");
                }
                else c.Note("no non-master pawn of the faction to stand in as a crafter");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Groups);
                var map = ctx.Map;
                float chance = MasterRoster.GroupChance;
                MasterRoster.GroupChance = 1f;
                try
                {
                    // A master who cannot fight, or is hurt, is not drawn into a group of fighters, so the expectation depends on who is free.
                    bool raidPossible = CouldJoin(world, specialist);
                    var raid = PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
                    {
                        groupKind = PawnGroupKindDefOf.Combat, faction = specialist, points = 1500f, tile = map.Tile,
                    }).ToList();
                    var inRaid = raid.Where(world.IsRosterMaster).ToList();
                    c.Observe("raid", raid.Count + " pawns, masters: " + string.Join(", ", inRaid.Select(Describe)));
                    // At chance 1 the mod adds one master, and vanilla may also reuse another free master from the world pawns, so at least one.
                    c.Step((inRaid.Count >= 1 || !raidPossible) && inRaid.All(m => m.Faction == specialist && names.Contains(m.Name.ToStringFull)), "the raid brings one or more of the faction's masters");
                    ReturnToWorld(raid);

                    var trading = specialists.FirstOrDefault(f => f.def.caravanTraderKinds.Any() && f.def.pawnGroupMakers != null
                        && f.def.pawnGroupMakers.Any(g => g.kindDef == PawnGroupKindDefOf.Trader));
                    if (trading == null) c.Note("no specialist faction sends trader caravans in this world");
                    else
                    {
                        // Vanilla sometimes generates a trader group in a way that leaves no pawn for the master (the master goes back to the
                        // world, which the last step checks), so a few caravans are tried and one must bring a master when one could join.
                        bool caravanPossible = CouldJoin(world, trading);
                        List<Pawn> caravan = null;
                        List<Pawn> inCaravan = null;
                        for (int attempt = 0; attempt < 6; attempt++)
                        {
                            if (caravan != null) ReturnToWorld(caravan);
                            caravan = PawnGroupMakerUtility.GeneratePawns(new PawnGroupMakerParms
                            {
                                groupKind = PawnGroupKindDefOf.Trader, faction = trading, points = 1000f, tile = map.Tile,
                            }).ToList();
                            inCaravan = caravan.Where(world.IsRosterMaster).ToList();
                            if (inCaravan.Count > 0) break;
                        }
                        c.Observe("caravan", trading.Name + ": " + caravan.Count + " pawns, masters: " + string.Join(", ", inCaravan.Select(Describe)));
                        c.Step((inCaravan.Count >= 1 || !caravanPossible) && inCaravan.All(m => m.Faction == trading), "the trader caravan brings one or more of the faction's masters");
                        c.Step(inCaravan.All(m => m.trader?.traderKind == null), "and the master is not the trader");
                        ReturnToWorld(caravan);
                    }
                }
                finally { MasterRoster.GroupChance = chance; }
                foreach (var lost in AllMasters(world).Where(p => !p.IsWorldPawn()))
                    c.Observe("master outside the world", $"{Describe(lost)} faction {lost.Faction?.Name} situation {Find.WorldPawns.GetSituation(lost)} spawned {lost.Spawned} map {lost.MapHeld} kind {lost.kindDef?.defName} dead {lost.Dead}");
                c.Step(AllMasters(world).All(p => p.IsWorldPawn()), "the masters are back in the world after the test");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Cleanup);
                var map = ctx.Map;
                // Spawning takes a pawn out of the world pawns and drops any pin; leaving a map passes it back without one.
                var traveller = world.MastersOf(specialist)[0].pawn;
                GenSpawn.Spawn(traveller, map.Center, map);
                traveller.DeSpawn();
                Find.WorldPawns.PassToWorld(traveller);
                c.Step(!Find.WorldPawns.ForcefullyKeptPawns.Contains(traveller), "the travelled master is back in the world without a pin");

                var all = AllMasters(world);
                var kept = Find.WorldPawns.gc.AccumulatePawnGCDataImmediate();
                var reasons = all.Select(p => kept.TryGetValue(p, out var r) ? r : "discard").ToList();
                c.Observe("reasons", string.Join(", ", reasons.Distinct()));
                c.Step(reasons.All(r => r != "discard" && r != "RandomlyKept" && r != "Relationship" && r != "Memory"), "cleanup holds every master for a lasting reason");
                c.Step(kept.TryGetValue(traveller, out var tr) && tr == Patch_WorldPawnGC_GetCriticalPawnReason.Reason, "the travelled master is kept as a roster master");
                for (int i = 0; i < GcPasses; i++) Find.WorldPawns.gc.RunGC();
                c.Step(all.All(p => !p.Discarded && p.IsWorldPawn()), "every master survives " + GcPasses + " cleanup passes");
                c.Step(AllMasters(world).Count == all.Count, "and every roster keeps its masters");
                c.Conclude();
            }

            {
                var c = ctx.Begin(Before);
                GenSpawn.Spawn(credited, ctx.Map.Center, ctx.Map);
                var fingerprint = Fingerprint(world);
                c.Observe("fingerprint", fingerprint);
                c.Step(credited.Spawned, "the credited item is on the map");
                c.Conclude();
                ctx.Remember("fingerprint", fingerprint);
                // Earlier batches in the same session may have logged unresolved references of their own; only new ones count.
                ctx.Remember("unresolvedBefore", Log.Messages.Count(m => (m.text ?? "").Contains("Could not resolve reference")).ToString());
                ctx.Remember("item", credited.thingIDNumber.ToString());
                ctx.Remember("maker", MakerRecords.Get(credited).MakerName);
            }
            yield return Wait.Reload();
            yield break;
        }

        yield return Wait.Ticks(2);
        {
            var c = ctx.Begin(After);
            var world = MakersMarkWorld.Current;
            if (!Kit.Require(ctx, After, (world != null, "the world component is on the loaded world"))) yield break;
            string before = ctx.Recall("fingerprint");
            c.Observe("before", before).Observe("after", Fingerprint(world));
            c.Step(before == Fingerprint(world), "every roster matches what was saved");
            var all = AllMasters(world);
            c.Step(world.All.SelectMany(d => d.Masters).All(m => m.pawn != null && !m.pawn.Discarded && m.tradition != null), "every roster entry resolves to a pawn and keeps its tradition");
            var item = ctx.Map.listerThings.AllThings.FirstOrDefault(t => t.thingIDNumber.ToString() == ctx.Recall("item"));
            var maker = item == null ? null : MakerRecords.Get(item).MakerName;
            c.Observe("item maker", maker);
            c.Step(maker != null && maker == ctx.Recall("maker") && all.Any(p => p.Name.ToStringFull == maker), "the credited item still names a living roster master");
            for (int i = 0; i < GcPasses; i++) Find.WorldPawns.gc.RunGC();
            c.Step(all.All(p => !p.Discarded && p.IsWorldPawn()) && before == Fingerprint(world), "rosters survive " + GcPasses + " more cleanup passes");
            var unresolved = Log.Messages.Where(m => (m.text ?? "").Contains("Could not resolve reference")).ToList();
            foreach (var m in unresolved.Take(3)) c.Note("logged: " + m.text.Split('\n')[0]);
            c.Step(unresolved.Count <= int.Parse(ctx.Recall("unresolvedBefore") ?? "0"), "loading logged no unresolved reference");
            c.Conclude();
        }
    }

    private static List<Faction> Specialists(MakersMarkWorld world) =>
        Find.FactionManager.AllFactionsListForReading.Where(f => world.SpecialtyOf(f) != null).ToList();

    private static bool CouldJoin(MakersMarkWorld world, Faction faction) => world.MastersOf(faction).Any(m => !m.held && m.pawn != null && !m.pawn.Dead && !m.pawn.Downed
        && Find.WorldPawns.GetSituation(m.pawn) == WorldPawnSituation.Free && !m.pawn.WorkTagIsDisabled(WorkTags.Violent));

    private static List<Pawn> AllMasters(MakersMarkWorld world) => world.All.SelectMany(d => d.Masters).Select(m => m.pawn).ToList();

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    // A generated group that never arrived: its pawns go back to the world the way pawns leaving a map do.
    private static void ReturnToWorld(List<Pawn> pawns)
    {
        foreach (var p in pawns)
            if (!p.Discarded && !p.IsWorldPawn()) Find.WorldPawns.PassToWorld(p);
    }

    private static string Describe(Pawn p) => p == null ? "null"
        : p.Name?.ToStringFull + " [" + p.thingIDNumber + (p.Dead ? " dead" : "") + (p.Discarded ? " discarded" : "") + " crafting "
          + p.skills?.GetSkill(SkillDefOf.Crafting).Level + "]";

    private static string Fingerprint(MakersMarkWorld world) => string.Join(";", world.All.Where(d => d.rosterBuilt).OrderBy(d => d.factionLoadId).Select(d =>
        d.factionLoadId + ":" + d.rosterCap + ":" + string.Join(",", d.Masters.Select(m => m.pawn?.thingIDNumber + "/" + m.pawn?.Name?.ToStringFull + "/" + m.tradition?.category))));
}
