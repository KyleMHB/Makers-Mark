using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMarkRemovalProbe;

// Developer-only mod for the removal check; never shipped. With Maker's Mark switched off it loads the save named by
// -removalProbeSave=<name>, runs 600 ticks, checks the save against -removalProbeExpect=<file> (written by the makersmark-removal
// batch), writes the findings to -removalProbeOut=<file> and quits. Without those arguments it does nothing.
// tools/removal-check/removal_check.py drives it.
[StaticConstructorOnStartup]
public static class RemovalProbe
{
    internal const int RunTicks = 600, FrameLimit = 20000, SpamRepeats = 20;

    private static readonly string save = Arg("removalProbeSave");
    private static readonly string output = Arg("removalProbeOut");
    private static readonly string expect = Arg("removalProbeExpect");

    static RemovalProbe()
    {
        if (save == null || output == null) return;
        Log.Message("[RemovalProbe] loading save " + save); // not translated
        // Waylith skips every frame while the window is unfocused unless run-in-background is on.
        Prefs.RunInBackground = true;
        UnityEngine.Application.runInBackground = true;
        LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame(save));
    }

    public static bool Active => save != null && output != null;

    private static string Arg(string name)
    {
        string prefix = "-" + name + "=";
        return Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?.Substring(prefix.Length);
    }

    private static IEnumerable<Thing> EverythingOnMaps()
    {
        foreach (var map in Find.Maps)
        {
            foreach (var thing in map.listerThings.AllThings) yield return thing;
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.inventory != null) foreach (var t in pawn.inventory.innerContainer) yield return t;
                if (pawn.equipment != null) foreach (var t in pawn.equipment.AllEquipmentListForReading) yield return t;
                if (pawn.apparel != null) foreach (var t in pawn.apparel.WornApparel) yield return t;
            }
        }
    }

    private static IEnumerable<Pawn> EveryPawn() =>
        PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.Concat(Find.WorldPawns.AllPawnsAliveOrDead).Distinct();

    internal static void Report(int ranTicks, string note)
    {
        var sb = new StringBuilder();
        int failed = 0;
        void Check(bool ok, string text)
        {
            if (!ok) failed++;
            sb.AppendLine((ok ? "PASS " : "FAIL ") + text);
        }

        sb.AppendLine("save: " + save);
        sb.AppendLine("note: " + note);
        sb.AppendLine("ticksRun: " + ranTicks);
        sb.AppendLine("activeMods: " + string.Join(", ", ModsConfig.ActiveModsInLoadOrder.Select(m => m.PackageId)));
        sb.AppendLine("gameComponents: " + string.Join(", ", Current.Game.components.Select(c => c?.GetType().Name ?? "null")));
        sb.AppendLine("worldComponents: " + string.Join(", ", Find.World.components.Select(c => c?.GetType().Name ?? "null")));
        Check(ModsConfig.ActiveModsInLoadOrder.All(m => m.PackageId != "kylemhb.makersmark"), "Maker's Mark is not loaded");
        Check(ranTicks >= RunTicks, $"the save played {ranTicks} ticks");

        var things = EverythingOnMaps().ToList();
        var byId = new Dictionary<int, Thing>();
        foreach (var t in things) byId[t.thingIDNumber] = t;
        var pawns = EveryPawn().GroupBy(p => p.thingIDNumber).ToDictionary(g => g.Key, g => g.First());
        var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists.ToList();
        Check(colonists.Count > 0 && colonists.All(p => p.Spawned), $"{colonists.Count} colonists, all spawned");
        Check(colonists.Any(p => RemovalProbeComponent.JobsStarted(p) > 0), "at least one colonist started a job");
        foreach (var pawn in colonists)
            sb.AppendLine($"  colonist {pawn.ThingID} ({pawn.LabelShort}): spawned {pawn.Spawned}, curJob {(pawn.CurJob == null ? "none" : pawn.CurJob.def?.defName ?? "NULL DEF")}, " +
                          $"queued {pawn.jobs?.jobQueue.Count ?? -1}, jobsStarted {RemovalProbeComponent.JobsStarted(pawn)}, traits {string.Join("/", pawn.story?.traits.allTraits.Select(t => t.def?.defName ?? "NULL") ?? new string[0])}");

        if (expect != null && File.Exists(expect))
        {
            foreach (var line in File.ReadAllLines(expect))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq), value = line.Substring(eq + 1);
                var parts = value.Split(',');
                int id = int.Parse(parts[0], CultureInfo.InvariantCulture);
                if (key == "tagged")
                {
                    float untagged = float.Parse(parts[1], CultureInfo.InvariantCulture), tagged = float.Parse(parts[2], CultureInfo.InvariantCulture);
                    if (!byId.TryGetValue(id, out var thing)) { Check(false, $"tagged item {id} is still in the colony"); continue; }
                    float now = thing.GetStatValue(StatDefOf.MeleeWeapon_DamageMultiplier);
                    bool hasComp = thing is ThingWithComps twc && twc.AllComps.Any(c => c.GetType().Name == "CompMakerTags");
                    Check(!hasComp && Math.Abs(now - untagged) <= 1e-3f * Math.Max(1f, untagged),
                        $"tagged item {thing.ThingID}: damage {now} (untagged {untagged}, was {tagged} with the tag), tag comp present {hasComp}");
                }
                else if (key == "gone")
                    Check(!byId.ContainsKey(id), $"thing {id} (a seal or license) is gone");
                else if (key == "pawn")
                {
                    string kind = parts.Length > 1 ? parts[1] : "";
                    bool master = parts.Length > 2 && parts[2] == "master";
                    if (!pawns.TryGetValue(id, out var pawn)) { Check(false, $"{kind} pawn {id} still exists"); continue; }
                    bool ok = !pawn.Dead && !pawn.Discarded;
                    if (kind == "colonist") ok &= pawn.Spawned && pawn.IsColonist;
                    if (kind == "prisoner") ok &= pawn.Spawned && pawn.IsPrisonerOfColony;
                    if (kind == "world") ok &= pawn.IsWorldPawn();
                    bool badTrait = pawn.story?.traits.allTraits.Any(t => t.def == null || t.def.defName.StartsWith("MakersMark_")) ?? false;
                    Check(ok && !badTrait, $"{kind} pawn {pawn.LabelShort} ({id}) is intact{(master ? " without the master trait" : "")}");
                }
            }
        }
        else sb.AppendLine("WARN no expectations file; only the log and the colonists were checked");

        var messages = Log.Messages.ToList();
        var issues = messages.Where(m => m.type != LogMessageType.Message).ToList();
        sb.AppendLine($"log: {issues.Count(m => m.type == LogMessageType.Error)} errors, {issues.Count(m => m.type == LogMessageType.Warning)} warnings");
        int spam = issues.Count(m => m.repeats >= SpamRepeats);
        Check(spam == 0, $"no logged line repeats {SpamRepeats} or more times (a per-tick failure)");
        foreach (var m in issues)
        {
            string text = m.text.Length > 400 ? m.text.Substring(0, 400) + " ..." : m.text;
            bool ours = text.IndexOf("MakersMark", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Maker's Mark", StringComparison.OrdinalIgnoreCase) >= 0;
            sb.AppendLine($"  [{m.type}] x{m.repeats} {(ours ? "(names the mod) " : "(other) ")}{text.Replace("\r", "").Replace("\n", " | ")}");
        }
        sb.AppendLine(failed == 0 ? "RESULT PASS" : $"RESULT FAIL ({failed} checks)");
        File.WriteAllText(output, sb.ToString());
        Root.Shutdown();
    }

    internal static string Output => output;
}

// Runs the probe's clock once the save is playing. A game component is added to every loaded game, so it needs no save data.
public class RemovalProbeComponent : GameComponent
{
    private static readonly Dictionary<Pawn, HashSet<int>> jobsStarted = new();
    private int startTick = -1, frames;
    private bool done;

    public RemovalProbeComponent(Game game)
    {
    }

    internal static int JobsStarted(Pawn pawn) => jobsStarted.TryGetValue(pawn, out var ids) ? ids.Count : 0;

    public override void GameComponentTick()
    {
        if (!RemovalProbe.Active) return;
        foreach (var pawn in PawnsFinder.AllMaps_FreeColonistsSpawned)
        {
            if (pawn.CurJob == null) continue;
            if (!jobsStarted.TryGetValue(pawn, out var ids)) jobsStarted[pawn] = ids = new HashSet<int>();
            ids.Add(pawn.CurJob.loadID);
        }
    }

    public override void GameComponentUpdate()
    {
        if (!RemovalProbe.Active || done) return;
        UnityEngine.Application.runInBackground = true;
        if (Current.ProgramState != ProgramState.Playing) return;
        frames++;
        if (startTick < 0)
        {
            startTick = Find.TickManager.TicksGame;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
        }
        int ran = Find.TickManager.TicksGame - startTick;
        if (ran < RemovalProbe.RunTicks && frames < RemovalProbe.FrameLimit) return;
        done = true;
        try
        {
            RemovalProbe.Report(ran, ran < RemovalProbe.RunTicks ? "frame limit reached first" : "ok"); // not translated
        }
        catch (Exception e)
        {
            File.WriteAllText(RemovalProbe.Output + ".error", e.ToString());
            Root.Shutdown();
        }
    }
}
