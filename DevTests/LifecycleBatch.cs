using System;
using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Masters who die or are captured are replaced after the cooldown, released masters rejoin, factions added during
// play get a roster at once, and a defeated faction's roster is dropped without breaking the items that name its masters.
public sealed class LifecycleBatch : Batch
{
    private const string P = "makersmark.lifecycle.";
    private const string Canary = P + "canary", Killed = P + "killed-master-replaced-after-cooldown", Released = P + "released-prisoner-rejoins",
        MidGame = P + "faction-added-mid-game", Before = P + "before-save", After = P + "reload-keeps-held-and-vacancies",
        Defeated = P + "defeated-faction-drops-roster";

    private const int ShortCooldown = 60, GcPasses = 3, MidGameTries = 6;

    public override string Id => "makersmark-lifecycle";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the world has a specialist faction with roster masters, and the replacement cooldown is one year"),
        new PlannedCase(Killed, Levels.Mechanical, "a killed master leaves the roster and is replaced once the cooldown has passed, not before"),
        new PlannedCase(Released, Levels.Mechanical, "a captured master stays on the roster as held, is not credited, leaves a vacancy; released, they work for the faction again and the vacancy is cancelled"),
        new PlannedCase(MidGame, Levels.Mechanical, "a faction added during play rolls a specialty and, if it specialises, has its roster the moment it is added"),
        new PlannedCase(Before, Levels.Mechanical, "a master is held prisoner over the save, with a vacancy pending"),
        new PlannedCase(After, Levels.Mechanical, "after save and load the held master, vacancies and rosters match and every reference resolves"),
        new PlannedCase(Defeated, Levels.Mechanical, "defeating a faction drops its roster for good: masters lose cleanup protection and credit, and items naming them keep their maker and tags"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        if (index == 1)
        {
            foreach (var w in AfterReload(ctx)) yield return w;
            yield break;
        }

        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        Faction faction;
        {
            var c = ctx.Begin(Canary);
            c.Step(world != null, "the Maker's Mark world component exists");
            if (world == null) yield break;
            faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => world.MastersOf(f).Count > 0 && !f.HostileTo(Faction.OfPlayer))
                ?? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => world.MastersOf(f).Count > 0);
            c.Observe("faction", faction?.Name);
            c.Step(faction != null, "a specialist faction has roster masters");
            c.Observe("cooldown", MakersMarkWorld.ReplacementCooldown);
            c.Step(MakersMarkWorld.ReplacementCooldown == GenDate.TicksPerYear, "the replacement cooldown is one in-game year");
            if (faction == null) yield break;
            c.Conclude();
        }
        var data = world.Get(faction);
        var tradition = world.SpecialtyOf(faction);

        {
            var c = ctx.Begin(Killed);
            var left = new List<RosterLeaveReason>();
            Action<RosterMaster, RosterLeaveReason> listen = (m, r) => left.Add(r);
            int cooldown = MakersMarkWorld.ReplacementCooldown;
            MakersMarkWorld.ReplacementCooldown = ShortCooldown;
            MakersMarkWorld.MasterLeftRoster += listen;
            try
            {
                int cap = data.rosterCap;
                c.Observe("cap", cap).Observe("roster", Roster(data));
                var victim = data.Masters.First(m => m.Active).pawn;
                GenSpawn.Spawn(victim, ctx.Map.Center, ctx.Map);
                victim.Kill(null);
                int killedAt = Find.TickManager.TicksGame;
                world.MaintainRosters();
                c.Observe("after kill", Roster(data)).Observe("vacancies", string.Join(",", data.Vacancies));
                c.Step(victim.Dead && !world.IsRosterMaster(victim), "the killed master is off the roster");
                c.Step(left.SequenceEqual(new[] { RosterLeaveReason.Died }), "and leaving was announced once, as a death");
                c.Step(data.Vacancies.Count == 1 && data.Vacancies[0] == killedAt + ShortCooldown, "one replacement is due after the cooldown");
                c.Step(data.ActiveCount == cap - 1, "no replacement yet");

                yield return Wait.Ticks(ShortCooldown / 2);
                world.MaintainRosters();
                c.Step(data.ActiveCount == cap - 1 && data.Vacancies.Count == 1, "still none halfway through the cooldown");

                yield return Wait.Ticks(ShortCooldown);
                world.MaintainRosters();
                c.Observe("after cooldown", Roster(data));
                var newcomer = data.Masters.LastOrDefault();
                c.Step(data.ActiveCount == cap && data.Vacancies.Count == 0, "once the cooldown passed the roster is back to its cap");
                c.Step(newcomer != null && newcomer.pawn != victim && Valid(newcomer, faction, tradition), "the replacement is a new master of the faction with the trait, high Crafting and its tradition");
                world.MaintainRosters();
                c.Step(data.Masters.Count == cap, "and no further master is made");
            }
            finally
            {
                MakersMarkWorld.ReplacementCooldown = cooldown;
                MakersMarkWorld.MasterLeftRoster -= listen;
            }
            c.Conclude();
        }

        {
            var c = ctx.Begin(Released);
            int cap = data.rosterCap;
            var entry = data.Masters.First(m => m.Active);
            var captive = entry.pawn;
            GenSpawn.Spawn(captive, CellFinder.RandomClosewalkCellNear(ctx.Map.Center, ctx.Map, 5), ctx.Map);
            captive.guest.CapturedBy(Faction.OfPlayer);
            world.MaintainRosters();
            c.Observe("roster", Roster(data)).Observe("vacancies", string.Join(",", data.Vacancies));
            c.Step(captive.IsPrisoner && world.IsRosterMaster(captive) && world.RosterEntryOf(captive)?.held == true, "the captured master stays on the roster, marked held");
            c.Step(data.ActiveCount == cap - 1 && data.Vacancies.Count == 1, "they no longer count toward the cap, and a replacement is due");
            string name = captive.Name.ToStringFull;
            var inSpecialty = GearClassifier.DefsIn(tradition.category).FirstOrDefault(tradition.AppliesTo);
            if (inSpecialty != null)
            {
                var makers = Enumerable.Range(0, 12).Select(_ =>
                {
                    var t = Make(inSpecialty);
                    MakerRecords.Stamp(t, faction, null, faction.Name, null, "Unnamed smith");
                    return MakerRecords.Get(t).MakerName;
                }).ToList();
                c.Observe("credited", string.Join(", ", makers.Distinct()));
                c.Step(!makers.Contains(name), "new gear never credits the held master");
            }

            GenGuest.PrisonerRelease(captive);
            world.MaintainRosters();
            c.Observe("after release", Roster(data));
            c.Step(captive.guest.Released && world.RosterEntryOf(captive)?.held == false, "released, the master works for the faction again");
            c.Step(data.ActiveCount == cap && data.Vacancies.Count == 0, "and the vacancy is cancelled");
            // Walking off the map, as a released prisoner does, ends their prisoner status.
            captive.ExitMap(false, Rot4.Invalid);
            world.MaintainRosters();
            c.Step(!captive.IsPrisoner && captive.IsWorldPawn() && world.RosterEntryOf(captive)?.held == false && data.ActiveCount == cap, "after leaving the map they are a free master in the world");
            var kept = Find.WorldPawns.gc.AccumulatePawnGCDataImmediate();
            c.Step(kept.TryGetValue(captive, out var reason) && reason == Patch_WorldPawnGC_GetCriticalPawnReason.Reason, "back in the world, cleanup keeps them as a roster master");

            // Held long enough for a replacement to be made: the release must not leave the roster over its cap.
            int oldCooldown = MakersMarkWorld.ReplacementCooldown;
            MakersMarkWorld.ReplacementCooldown = ShortCooldown;
            Pawn again = null, surplus = null;
            try
            {
                again = data.Masters.First(m => m.Active).pawn;
                GenSpawn.Spawn(again, CellFinder.RandomClosewalkCellNear(ctx.Map.Center, ctx.Map, 5), ctx.Map);
                again.guest.CapturedBy(Faction.OfPlayer);
                world.MaintainRosters();
                c.Step(world.RosterEntryOf(again)?.held == true && data.Vacancies.Count == 1, "captured again, with a replacement due");
                yield return Wait.Ticks(ShortCooldown + 5);
                world.MaintainRosters();
                surplus = data.Masters.LastOrDefault()?.pawn;
                c.Step(data.ActiveCount == cap && data.Masters.Count == cap + 1 && surplus != again, "a replacement was made while they were held");
                GenGuest.PrisonerRelease(again);
                world.MaintainRosters();
                c.Observe("after the late release", Roster(data));
                c.Step(world.RosterEntryOf(again)?.held == false && data.ActiveCount == cap, "released, they return and the roster is at its cap, not over it");
                c.Step(data.Masters.Count == cap && !world.IsRosterMaster(surplus), "the newest replacement is off the roster to make room");
                world.MaintainRosters();
                c.Step(data.Masters.Count == cap && data.Vacancies.Count == 0, "and no further master is made");
                again.ExitMap(false, Rot4.Invalid);
                world.MaintainRosters();
            }
            finally { MakersMarkWorld.ReplacementCooldown = oldCooldown; }
            c.Conclude();
        }

        {
            var c = ctx.Begin(MidGame);
            var def = Find.FactionManager.AllFactionsListForReading.Where(f => world.SpecialtyOf(f) != null).Select(f => f.def).First();
            c.Observe("def", def.defName);
            int specialists = 0, problems = 0;
            for (int i = 0; i < MidGameTries && specialists == 0; i++)
            {
                int tick = Find.TickManager.TicksGame;
                FactionGenerator.CreateFactionAndAddToManager(def);
                var added = Find.FactionManager.AllFactionsListForReading.OrderByDescending(f => f.loadID).First();
                // Checked in the same tick it was added: the periodic check would build a roster within 2500 ticks anyway.
                var d = world.Get(added);
                var roster = world.MastersOf(added);
                c.Observe(added.Name, (d?.specialty == null ? "no specialty" : d.specialty.category + ", roster " + roster.Count + "/" + d.rosterCap)
                    + (Find.TickManager.TicksGame == tick ? "" : " (ticks passed)"));
                if (d?.specialty == null) continue;
                specialists++;
                if (!d.rosterBuilt || roster.Count != d.rosterCap || d.rosterCap < MakersMarkWorld.MinRoster || d.rosterCap > MakersMarkWorld.MaxRoster
                    || !roster.All(m => Valid(m, added, d.specialty)))
                    problems++;
            }
            c.Step(specialists > 0, "a faction added during play rolled a specialty");
            c.Step(specialists > 0 && problems == 0, "and has its full roster of valid masters at once");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Before);
            var entry = data.Masters.First(m => m.Active);
            var captive = entry.pawn;
            GenSpawn.Spawn(captive, CellFinder.RandomClosewalkCellNear(ctx.Map.Center, ctx.Map, 5), ctx.Map);
            captive.guest.CapturedBy(Faction.OfPlayer);
            world.MaintainRosters();
            c.Step(entry.held && data.Vacancies.Count == 1, "a master is held prisoner with a replacement pending");
            var fingerprint = Fingerprint(world);
            c.Observe("fingerprint", fingerprint);
            c.Conclude();
            ctx.Remember("fingerprint", fingerprint);
            // Earlier batches in the same session may have logged unresolved references of their own; only new ones count.
            ctx.Remember("unresolvedBefore", Log.Messages.Count(m => (m.text ?? "").Contains("Could not resolve reference")).ToString());
            ctx.Remember("captive", captive.thingIDNumber.ToString());
            ctx.Remember("faction", faction.loadID.ToString());
        }
        yield return Wait.Reload();
    }

    private IEnumerable<Wait> AfterReload(BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        var world = MakersMarkWorld.Current;
        {
            var c = ctx.Begin(After);
            if (!Kit.Require(ctx, After, (world != null, "the world component is on the loaded world"))) yield break;
            string before = ctx.Recall("fingerprint");
            c.Observe("before", before).Observe("after", Fingerprint(world));
            c.Step(before == Fingerprint(world), "rosters, held flags and vacancies match what was saved");
            var captive = ctx.Map.mapPawns.AllPawns.FirstOrDefault(p => p.thingIDNumber.ToString() == ctx.Recall("captive"));
            c.Step(captive != null && captive.IsPrisoner && world.RosterEntryOf(captive)?.held == true, "the captured master is still a held roster master");
            var unresolved = Log.Messages.Where(m => (m.text ?? "").Contains("Could not resolve reference")).ToList();
            int unresolvedBefore = int.Parse(ctx.Recall("unresolvedBefore") ?? "0");
            foreach (var m in unresolved.Take(3)) c.Note("logged: " + m.text.Split('\n')[0]);
            c.Step(unresolved.Count <= unresolvedBefore, "loading logged no unresolved reference");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Defeated);
            // The faction holding a prisoner master over the save, and one whose masters are free to be credited.
            var heldFaction = Find.FactionManager.AllFactionsListForReading.First(f => f.loadID.ToString() == ctx.Recall("faction"));
            var faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f != heldFaction && world.Get(f)?.ActiveCount > 0)
                ?? heldFaction;
            var data = world.Get(faction);
            var heldData = world.Get(heldFaction);
            var tradition = data.specialty;
            var names = data.Masters.Where(m => m.Active).Select(m => m.pawn.Name.ToStringFull).ToList();
            var former = data.Masters.Concat(heldData.Masters).Select(m => m.pawn).Distinct().ToList();
            c.Observe("held faction", heldFaction.Name + ": " + Roster(heldData));
            var inSpecialty = GearClassifier.DefsIn(tradition.category).FirstOrDefault(tradition.AppliesTo);
            if (!Kit.Require(ctx, Defeated, (inSpecialty != null, "the specialty has an item at the faction's tech level"))) yield break;
            var item = Make(inSpecialty);
            MakerRecords.Stamp(item, faction, null, faction.Name, null, "Unnamed smith");
            GenSpawn.Spawn(item, ctx.Map.Center, ctx.Map);
            string maker = MakerRecords.Get(item).MakerName;
            string tags = TagText(item);
            c.Observe("faction", faction.Name).Observe("masters", string.Join(", ", names)).Observe("item maker", maker).Observe("tags", tags);
            c.Step(names.Contains(maker), "before the defeat, the item names one of its masters");

            faction.defeated = true;
            heldFaction.defeated = true;
            // The roster is only cleared at the next check, so crediting must look at the defeat itself.
            var early = Make(inSpecialty);
            MakerRecords.Stamp(early, faction, null, faction.Name, null, "Unnamed smith");
            c.Step(!names.Contains(MakerRecords.Get(early).MakerName), "gear stamped right after the defeat, before any roster check, credits none of its masters");
            world.MaintainRosters();
            c.Step(world.MastersOf(faction).Count == 0 && data.Vacancies.Count == 0, "the defeated faction has no roster and no replacement pending");
            c.Step(world.MastersOf(heldFaction).Count == 0 && heldData.Vacancies.Count == 0, "nor has a defeated faction whose master was held prisoner");
            c.Step(former.All(p => !world.IsRosterMaster(p)), "their masters, free or held, are no longer roster masters");
            var kept = Find.WorldPawns.gc.AccumulatePawnGCDataImmediate();
            c.Step(former.All(p => !kept.TryGetValue(p, out var r) || r != Patch_WorldPawnGC_GetCriticalPawnReason.Reason), "and cleanup no longer keeps them as roster masters");
            var fresh = Make(inSpecialty);
            MakerRecords.Stamp(fresh, faction, null, faction.Name, null, "Unnamed smith");
            c.Step(!names.Contains(MakerRecords.Get(fresh).MakerName), "new gear of the faction no longer credits them");

            world.MaintainRosters();
            c.Step(world.MastersOf(faction).Count == 0, "the roster is not rebuilt");
            for (int i = 0; i < GcPasses; i++) Find.WorldPawns.gc.RunGC();
            c.Observe("item maker after cleanup", MakerRecords.Get(item).MakerName).Observe("tags after cleanup", TagText(item));
            c.Step(MakerRecords.Get(item).MakerName == maker && TagText(item) == tags, "after " + GcPasses + " cleanup passes the item keeps its maker and tags");
            string shown = null;
            try { shown = item.GetInspectString() + item.DescriptionDetailed + string.Join("", CompMakerTags.Of(item).Tags.Select(t => t.Describe())); }
            catch (Exception e) { c.Note("showing the item threw: " + e.Message); }
            c.Step(shown != null, "the item's inspect text, description and tags still show");
            c.Conclude();
        }
    }

    private static bool Valid(RosterMaster m, Faction faction, Tradition tradition)
    {
        var p = m.pawn;
        return p != null && !p.Dead && !p.Discarded && p.Faction == faction && p.Name != null
            && p.story.traits.HasTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman)
            && p.skills.GetSkill(SkillDefOf.Crafting).Level >= MakersMarkWorld.MinCrafting
            && m.tradition != null && m.tradition.SameAs(tradition);
    }

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    private static string TagText(Thing t) => string.Join("|", (CompMakerTags.Of(t)?.Tags ?? (IReadOnlyList<Tradition>)Array.Empty<Tradition>()).Select(x => x.factionLoadId + ":" + x.category + ":" + x.bonusDefName + ":" + x.percent));

    private static string Roster(FactionData d) => string.Join(", ", d.Masters.Select(m =>
        m.pawn?.Name?.ToStringShort + (m.pawn?.Dead == true ? " dead" : "") + (m.held ? " held" : "")));

    private static string Fingerprint(MakersMarkWorld world) => string.Join(";", world.All.Where(d => d.rosterBuilt).OrderBy(d => d.factionLoadId).Select(d =>
        d.factionLoadId + ":" + d.rosterCap + ":" + string.Join(",", d.Masters.Select(m => m.pawn?.thingIDNumber + (m.held ? "h" : ""))) + ":" + string.Join(",", d.Vacancies)));
}
