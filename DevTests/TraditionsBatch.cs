using System.Collections.Generic;
using System.Linq;
using MakerRecord;
using RimWorld;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The colony learns traditions from captured masters (a warden's talks) and from masters who join, and only a
// colony master crafts with them. Known traditions survive a save.
public sealed class TraditionsBatch : Batch
{
    private const string P = "makersmark.traditions.";
    private const string Canary = P + "canary", Warden = P + "warden-learns-from-captured-master", Recruit = P + "recruited-master-teaches-at-once",
        Crafting = P + "only-colony-masters-craft-with-traditions", Before = P + "before-save", After = P + "reload-keeps-known-traditions",
        Defeated = P + "held-master-teaches-after-faction-defeat", Enslaved = P + "enslaved-master-rejoins-roster-when-freed";

    public override string Id => "makersmark-traditions";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the learn interaction, work giver, job and talk are loaded, the colony starts knowing nothing, and two specialist factions have masters"),
        new PlannedCase(Warden, Levels.PlayerWorkflow, "a warden with the interaction on talks to a captured master over separate sessions: the tradition is not known after the first and is known after the last"),
        new PlannedCase(Recruit, Levels.Mechanical, "a master of another faction who joins the colony teaches their tradition at once, and it stays after they leave the roster"),
        new PlannedCase(Crafting, Levels.Mechanical, "gear a colony master crafts carries a known tradition in its category; the same gear from a non-master, an unknown tradition or the wrong category does not"),
        new PlannedCase(Enslaved, Levels.Mechanical, "an enslaved master leaves the roster; handed back by imprisoning, or emancipated and gone home, they rejoin it and the vacancy is cancelled"),
        new PlannedCase(Defeated, Levels.Mechanical, "a master the colony holds keeps their tradition to teach after their faction is defeated and its roster dropped"),
        new PlannedCase(Before, Levels.Mechanical, "the known traditions are fingerprinted"),
        new PlannedCase(After, Levels.Mechanical, "after save and load the colony still knows the same traditions, the recruited master still crafts with them, and the held master of the defeated faction can still teach"),
    };

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        var world = MakersMarkWorld.Current;
        if (index == 1)
        {
            yield return Wait.Ticks(2);
            var c = ctx.Begin(After);
            var colony = ColonyTraditions.Current;
            if (!Kit.Require(ctx, After, (colony != null, "the colony traditions component is on the loaded world"))) yield break;
            c.Observe("before", ctx.Recall("known")).Observe("after", Fingerprint(colony));
            c.Step(Fingerprint(colony) == ctx.Recall("known"), "the colony knows the same traditions as before the save");
            c.Step(colony.Known.All(t => t.Bonus != null), "every known tradition still resolves to its trait");
            var master = Find.CurrentMap.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber.ToString() == ctx.Recall("master"));
            if (master == null) c.Note("the recruited master is not on the loaded map");
            else
            {
                var def = GearClassifier.DefsIn(colony.Known[0].category).FirstOrDefault(colony.Known[0].AppliesTo);
                var item = Make(def);
                MakerRecords.Stamp(item, Faction.OfPlayer, master, Faction.OfPlayer.Name, null, master.Name.ToStringFull);
                c.Step(CompMakerTags.Of(item)?.Tags.Any(t => t.SameAs(colony.Known[0])) == true, "the master crafts with a tradition learned before the save");
            }
            var held = Find.CurrentMap.mapPawns.PrisonersOfColony.FirstOrDefault(p => p.thingIDNumber.ToString() == ctx.Recall("held"));
            var heldTradition = held == null ? null : ColonyTraditions.TraditionOf(held);
            c.Step(heldTradition != null && heldTradition.factionLoadId + "/" + heldTradition.category == ctx.Recall("heldTradition"),
                "the held master of the defeated faction can still teach their tradition");
            var unresolved = Log.Messages.Where(m => (m.text ?? "").Contains("Could not resolve reference")).ToList();
            int unresolvedBefore = int.Parse(ctx.Recall("unresolvedBefore") ?? "0");
            c.Step(unresolved.Count <= unresolvedBefore, "loading logged no unresolved reference");
            c.Conclude();
            yield break;
        }

        yield return Wait.Ticks(2);
        var colonyNow = ColonyTraditions.Current;
        List<Faction> specialists = null;
        {
            var c = ctx.Begin(Canary);
            c.Step(colonyNow != null, "the colony traditions component exists");
            c.Step(MakersMarkLearnDefOf.MakersMark_LearnTradition != null && MakersMarkLearnDefOf.MakersMark_LearnTradition_Job != null
                && MakersMarkLearnDefOf.MakersMark_LearnTraditionTalk != null, "the interaction, job and talk defs are loaded");
            c.Step(DefDatabase<WorkGiverDef>.GetNamedSilentFail("MakersMark_LearnTradition") != null, "the work giver is loaded");
            if (colonyNow == null || world == null) yield break;
            c.Step(colonyNow.Known.Count == 0, "a new colony knows no tradition");
            specialists = Find.FactionManager.AllFactionsListForReading.Where(f => world.MastersOf(f).Any(m => m.pawn != null && !m.pawn.Dead)).ToList();
            c.Observe("specialists with masters", string.Join(", ", specialists.Select(f => f.Name)));
            c.Step(specialists.Count >= 2, "two specialist factions have masters");
            if (specialists.Count < 2) yield break;
            c.Conclude();
        }

        var captive = world.MastersOf(specialists[0])[0].pawn;
        var captiveTradition = world.MastersOf(specialists[0])[0].tradition;
        int needed = ColonyTraditions.SessionsNeeded;
        ColonyTraditions.SessionsNeeded = 2;
        {
            var c = ctx.Begin(Warden);
            var map = ctx.Map;
            // A closed cell: an unguarded prisoner in the open walks off the map.
            var area = Kit.Area(ctx, 9, 9);
            Kit.Room(ctx, area, new IntVec3(area.CenterCell.x, 0, area.minZ));
            GenSpawn.Spawn(captive, area.CenterCell + new IntVec3(2, 0, 0), map);
            captive.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            captive.guest.ToggleNonExclusiveInteraction(MakersMarkLearnDefOf.MakersMark_LearnTradition, true);
            var warden = Kit.Worker(ctx, area.CenterCell + new IntVec3(-2, 0, 0), WorkTypeDefOf.Warden, SkillDefOf.Social);
            ctx.Setup($"{captive.LabelShort}, a {specialists[0].Name} master, is a prisoner with Learn tradition switched on; {warden.LabelShort} is the only warden");
            c.Observe("tradition", captiveTradition.category + " " + captiveTradition.Describe());
            c.Step(!colonyNow.Knows(captiveTradition), "the tradition is not known before any talk");
            c.Observe("right after setup", "spawned " + captive.Spawned + " enabled " + captive.guest.IsInteractionEnabled(MakersMarkLearnDefOf.MakersMark_LearnTradition)
                + " roster " + world.IsRosterMaster(captive) + " faction " + captive.Faction?.Name + " host " + captive.HostFaction?.Name + " status " + captive.guest.GuestStatus);
            yield return Wait.Ticks(300);
            c.Observe("after 300 ticks", "spawned " + captive.Spawned + " enabled " + captive.guest.IsInteractionEnabled(MakersMarkLearnDefOf.MakersMark_LearnTradition)
                + " roster " + world.IsRosterMaster(captive) + " faction " + captive.Faction?.Name + " host " + captive.HostFaction?.Name + " job " + captive.CurJob?.def?.defName
                + " map " + captive.MapHeld + " pos " + captive.PositionHeld);

            // One session, then past the wait between sessions.
            for (int t = 0; t < 8 && colonyNow.SessionsDone(captive) < 1; t++) yield return Wait.Ticks(500);
            c.Observe("sessions after first wait", colonyNow.SessionsDone(captive));
            var giver = DefDatabase<WorkGiverDef>.GetNamed("MakersMark_LearnTradition").Worker as WorkGiver_Scanner;
            c.Observe("warden job", warden.CurJob?.def?.defName + " / " + warden.jobs?.curDriver?.GetType().Name);
            c.Observe("giver has job", giver.HasJobOnThing(warden, captive) + " wanted " + WorkGiver_Warden_LearnTradition.Wanted(captive)
                + " secure " + captive.guest.PrisonerIsSecure + " scheduled " + captive.guest.ScheduledForInteraction + " awake " + captive.Awake()
                + " prisoner " + captive.IsPrisonerOfColony + " spawned " + captive.Spawned + " forbidden " + captive.IsForbidden(warden)
                + " warden-enabled " + !warden.WorkTypeIsDisabled(WorkTypeDefOf.Warden) + " prio " + warden.workSettings.GetPriority(WorkTypeDefOf.Warden));
            c.Step(colonyNow.SessionsDone(captive) == 1, "the warden finished one talking session");
            c.Step(!colonyNow.Knows(captiveTradition), "the tradition is still not known after one session");
            captive.mindState.lastAssignedInteractTime = -99999;
            captive.mindState.interactionsToday = 0;
            for (int t = 0; t < 16 && !colonyNow.Knows(captiveTradition); t++) yield return Wait.Ticks(500);
            c.Step(colonyNow.Knows(captiveTradition), "the colony knows the tradition after the last session");
            c.Step(colonyNow.Known.Any(k => k.SameAs(captiveTradition) && k.percent == captiveTradition.percent), "and the known list shows it with the master's trait size");
            c.Step(colonyNow.Known.Count == 1, "and nothing else was learned");
            c.Conclude();
            // Done with the prisoner: leave the map quiet for the remaining cases.
            captive.guest.ToggleNonExclusiveInteraction(MakersMarkLearnDefOf.MakersMark_LearnTradition, false);
            warden.workSettings.SetPriority(WorkTypeDefOf.Warden, 0);
        }
        ColonyTraditions.SessionsNeeded = needed;

        var joiner = world.MastersOf(specialists[1])[0].pawn;
        var joinerEntry = world.MastersOf(specialists[1])[0];
        var joinerTradition = joinerEntry.tradition;
        {
            var c = ctx.Begin(Recruit);
            // A clear patch, not a fixed offset from the centre: the map is random and the centre may be rock or water.
            var open = Kit.Area(ctx, 9, 7);
            GenSpawn.Spawn(joiner, open.CenterCell + new IntVec3(-3, 0, 0), ctx.Map);
            c.Step(!colonyNow.Knows(joinerTradition), "the second faction's tradition is not known before the master joins");
            joiner.SetFaction(Faction.OfPlayer);
            c.Step(joiner.Faction == Faction.OfPlayer, "the master is now a colonist");
            c.Step(colonyNow.Knows(joinerTradition), "their tradition is known at once");
            c.Step(colonyNow.Known.Count == 2, "and the colony now knows two traditions");
            // The roster drops them at its next pass; the tradition stays.
            var data = world.Get(specialists[1]);
            world.RemoveMaster(data, joiner);
            c.Step(!world.IsRosterMaster(joiner) && colonyNow.Knows(joinerTradition), "the tradition stays after the master leaves their faction's roster");
            c.Step(!ReferenceEquals(colonyNow.Known.First(k => k.SameAs(joinerTradition)), joinerTradition), "the colony keeps its own copy");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Crafting);
            var known = colonyNow.Known[0];
            var def = GearClassifier.DefsIn(known.category).FirstOrDefault(known.AppliesTo);
            var otherCategory = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => GearClassifier.TakesTags(d)
                && colonyNow.Known.All(k => GearClassifier.Classify(d) != k.category));
            var plain = Kit.Worker(ctx, Kit.Area(ctx, 5, 5).CenterCell, WorkTypeDefOf.Crafting, SkillDefOf.Crafting);
            if (!Kit.Require(ctx, Crafting, (def != null, "a known tradition's category has an item at the faction's tech level"))) yield break;
            c.Observe("item", def.defName).Observe("tradition", known.category + " " + known.Describe());

            var byMaster = Make(def);
            MakerRecords.Stamp(byMaster, Faction.OfPlayer, joiner, Faction.OfPlayer.Name, null, joiner.Name.ToStringFull);
            var tags = CompMakerTags.Of(byMaster)?.Tags;
            c.Step(tags != null && tags.Any(t => t.SameAs(known)), "gear the colony master crafts carries the known tradition");

            var byPlain = Make(def);
            MakerRecords.Stamp(byPlain, Faction.OfPlayer, plain, Faction.OfPlayer.Name, null, plain.Name.ToStringFull);
            c.Step(CompMakerTags.Of(byPlain)?.Tags.Count == 0, "the same gear from a non-master crafter carries no tag");

            if (otherCategory != null)
            {
                var elsewhere = Make(otherCategory);
                MakerRecords.Stamp(elsewhere, Faction.OfPlayer, joiner, Faction.OfPlayer.Name, null, joiner.Name.ToStringFull);
                c.Step(CompMakerTags.Of(elsewhere)?.Tags.Count == 0, "gear in a category the colony knows no tradition for carries no tag from the master");
            }
            else c.Note("every tag-taking category has a known tradition in this world");

            // Eras: a colony master reaches the higher of the colony's era and the faction's tech level, and no further.
            var era = ColonyTraditions.ColonyEra;
            var reach = era > known.techLevel ? era : known.techLevel;
            c.Observe("eras", "colony " + era + ", faction " + known.techLevel);
            ThingDef InCategory(System.Func<ThingDef, bool> where) => DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d =>
                GearClassifier.TakesTags(d) && GearClassifier.Classify(d) == known.category && where(d));
            var above = InCategory(d => !GearClassifier.AtOrBelow(d, reach));
            if (above == null) c.Note("no gear in the category sits above both the colony's era and the faction's tech level");
            else
            {
                var tooNew = Make(above);
                MakerRecords.Stamp(tooNew, Faction.OfPlayer, joiner, Faction.OfPlayer.Name, null, joiner.Name.ToStringFull);
                c.Step(CompMakerTags.Of(tooNew)?.Tags.Any(t => t.SameAs(known)) != true, "gear above the colony's era and the faction's does not take it");
            }
            var colonyEraOnly = InCategory(d => GearClassifier.AtOrBelow(d, era) && !GearClassifier.AtOrBelow(d, known.techLevel));
            if (colonyEraOnly == null) c.Note("no gear in the category sits above the faction's tech level but within the colony's era");
            else
            {
                var ours = Make(colonyEraOnly);
                MakerRecords.Stamp(ours, Faction.OfPlayer, joiner, Faction.OfPlayer.Name, null, joiner.Name.ToStringFull);
                c.Step(CompMakerTags.Of(ours)?.Tags.Any(t => t.SameAs(known)) == true, "gear of the colony's era above the faction's takes it");
            }
            c.Conclude();
        }

        {
            var c = ctx.Begin(Enslaved);
            var home = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f != specialists[0] && world.Get(f)?.ActiveCount > 0);
            if (!Kit.Require(ctx, Enslaved, (home != null, "a specialist faction besides the held master's has a free master"))) yield break;
            var data = world.Get(home);
            int active = data.ActiveCount, vacancies = data.Vacancies.Count;
            var slave = data.Masters.First(m => m.Active).pawn;
            c.Observe("faction", home.Name).Observe("roster", active + " active of " + data.rosterCap + ", " + vacancies + " pending");
            GenSpawn.Spawn(slave, Kit.Area(ctx, 5, 5).CenterCell, ctx.Map);
            slave.guest.CapturedBy(Faction.OfPlayer);
            world.MaintainRosters();
            slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
            c.Step(slave.IsSlave && slave.Faction == Faction.OfPlayer && !world.IsRosterMaster(slave), "enslaved, the master leaves their faction's roster");
            // Imprisoning a slave hands them back to the faction they were taken from.
            slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            c.Step(slave.Faction == home && world.IsRosterMaster(slave), "imprisoned, they are back in their faction and on its roster");
            world.MaintainRosters();
            c.Step(world.RosterEntryOf(slave)?.held == true, "held, as any captured master is");
            slave.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Slave);
            c.Step(!world.IsRosterMaster(slave), "enslaved again, off the roster");
            GenGuest.EmancipateSlave(slave, slave);
            slave.ExitMap(false, Rot4.Invalid);
            world.MaintainRosters();
            c.Observe("after", "faction " + slave.Faction?.Name + ", roster " + data.ActiveCount + " active, " + data.Vacancies.Count + " pending");
            c.Step(slave.Faction == home && world.RosterEntryOf(slave)?.held == false, "emancipated, they go home and work for their faction again");
            c.Step(data.ActiveCount == active && data.Vacancies.Count == vacancies, "the roster is as it was, with no replacement pending");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Defeated);
            // The warden case's captive is still held in their cell.
            c.Step(captive.IsPrisonerOfColony, "the first faction's master is still the colony's prisoner");
            specialists[0].defeated = true;
            world.MaintainRosters();
            c.Step(!world.IsRosterMaster(captive), "the defeated faction's roster is dropped, the held master with it");
            c.Step(ColonyTraditions.TraditionOf(captive)?.SameAs(captiveTradition) == true, "the held master still has their tradition to teach");
            c.Conclude();
            ctx.Remember("held", captive.thingIDNumber.ToString());
            ctx.Remember("heldTradition", captiveTradition.factionLoadId + "/" + captiveTradition.category);
        }

        {
            var c = ctx.Begin(Before);
            var fingerprint = Fingerprint(colonyNow);
            c.Observe("known", fingerprint);
            c.Step(colonyNow.Knows(captiveTradition) && colonyNow.Knows(joinerTradition), "the warden's and the recruit's traditions are known");
            c.Conclude();
            ctx.Remember("known", fingerprint);
            // Earlier batches in the same session may have logged unresolved references of their own; only new ones count.
            ctx.Remember("unresolvedBefore", Log.Messages.Count(m => (m.text ?? "").Contains("Could not resolve reference")).ToString());
            ctx.Remember("master", joiner.thingIDNumber.ToString());
        }
        yield return Wait.Reload();
    }

    private static Thing Make(ThingDef def) => ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

    private static string Fingerprint(ColonyTraditions colony) =>
        string.Join(";", colony.Known.Select(t => t.factionLoadId + "/" + t.factionName + "/" + t.category + "/" + t.bonusDefName + "/" + t.percent + "/" + t.techLevel));
}
