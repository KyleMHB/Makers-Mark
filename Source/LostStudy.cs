using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace MakersMark;

/// <summary>
/// Marks a research bench as a place to study lost tradition fragments, and says how long the study takes there
/// (1.7/Patches/LostFragmentBenches.xml). Add it to a modded bench's def, or patch it in.
/// </summary>
public class LostStudyBench : DefModExtension
{
    /// <summary>
    /// Hours of work by a researcher with a research speed of 1 that finish the study at this bench. A shorter time is a faster
    /// bench. Work done at one bench counts at another as the share of the whole study.
    /// </summary>
    public float studyHours = 60f;
}

/// <summary>
/// How far the colony has studied each lost tradition's fragments, as a share of the whole study. Saved with the world.
/// Finishing the study teaches the tradition through <see cref="ColonyTraditions.Learn"/>, as the dev action does.
/// </summary>
public sealed class LostStudies : WorldComponent
{
    /// <summary>One game hour in ticks.</summary>
    public const float TicksPerHour = 2500f;

    private Dictionary<string, float> progress = new Dictionary<string, float>();

    public LostStudies(World world) : base(world) { }

    public static LostStudies Current => Find.World?.GetComponent<LostStudies>();

    /// <summary>The share of the study done, 0 to 1.</summary>
    public float ProgressOf(Tradition tradition) =>
        tradition?.lostDefName != null && progress.TryGetValue(tradition.lostDefName, out var share) ? share : 0f;

    /// <summary>True when the colony can study the tradition on this map: it does not know it and all its fragments lie here.</summary>
    public static bool CanStudy(Map map, Tradition tradition)
    {
        if (map == null || tradition?.Lost == null || ColonyTraditions.Current?.Knows(tradition) != false) return false;
        return LostFragments.HeldOn(map).Where(f => f.TraditionDefName == tradition.lostDefName).Select(f => f.Number).Distinct().Count() == LostFragments.PerTradition;
    }

    /// <summary>
    /// The lost tradition a researcher on this map should study next, or null when none can be studied. A study already begun
    /// goes first, so work is not spread over several.
    /// </summary>
    public static Tradition NextToStudy(Map map)
    {
        var lost = LostTraditions.Current;
        var studies = Current;
        if (lost == null || studies == null) return null;
        Tradition best = null;
        foreach (var tradition in lost.Drawn)
            if (CanStudy(map, tradition) && (best == null || studies.ProgressOf(tradition) > studies.ProgressOf(best))) best = tradition;
        return best;
    }

    /// <summary>
    /// Adds work to the tradition's study, as a share of the whole. On reaching the whole the colony learns the tradition and
    /// true is returned.
    /// </summary>
    public bool Advance(Tradition tradition, float share)
    {
        if (tradition?.lostDefName == null) return false;
        float total = ProgressOf(tradition) + share;
        if (total < 1f)
        {
            progress[tradition.lostDefName] = total;
            return false;
        }
        progress.Remove(tradition.lostDefName);
        ColonyTraditions.Current?.Learn(tradition);
        return true;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref progress, "makersMarkLostStudyProgress", LookMode.Value, LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) progress ??= new Dictionary<string, float>();
    }
}

/// <summary>
/// Hands a researcher the study of a lost tradition's fragments at a bench that takes it, when the colony holds all three on
/// the map. Any colonist who can research may do it.
/// </summary>
public class WorkGiver_StudyFragments : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.ResearchBench);

    public override bool ShouldSkip(Pawn pawn, bool forced = false) => LostStudies.NextToStudy(pawn.Map) == null;

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Building_ResearchBench bench || bench.def.GetModExtension<LostStudyBench>() == null) return false;
        if (bench.IsForbidden(pawn) || LostStudies.NextToStudy(bench.Map) == null) return false;
        var power = bench.GetComp<CompPowerTrader>();
        if (power != null && !power.PowerOn) return false;
        if (!pawn.CanReserve(bench, 1, -1, null, forced)) return false;
        return !bench.def.hasInteractionCell || pawn.CanReserveSittableOrSpot(bench.InteractionCell, forced);
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) =>
        JobMaker.MakeJob(LostFragmentDefOf.MakersMark_StudyFragments_Job, t);

    public override float GetPriority(Pawn pawn, TargetInfo t) => 1f / (t.Thing.def.GetModExtension<LostStudyBench>()?.studyHours ?? 60f);
}

/// <summary>
/// Studying the fragments at a research bench. Progress is kept by the world (<see cref="LostStudies"/>), so a researcher who
/// stops, or a save, loses none of it; the bench sets how much work the whole study takes. Ends when the colony has learned the
/// tradition.
/// </summary>
public class JobDriver_StudyFragments : JobDriver
{
    private string studying;

    private Building_ResearchBench Bench => (Building_ResearchBench)TargetThingA;

    // Chosen the first time it is asked for, which is the arrival tick: the toil's fail checks run before its init action.
    private Tradition Studying
    {
        get
        {
            if (studying == null) studying = LostStudies.NextToStudy(Bench.Map)?.lostDefName;
            return studying == null ? null : LostTraditions.Current?.Drawn.FirstOrDefault(t => t.lostDefName == studying);
        }
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (!pawn.Reserve(Bench, job, 1, -1, null, errorOnFailed)) return false;
        return !Bench.def.hasInteractionCell || pawn.ReserveSittableOrSpot(Bench.InteractionCell, job, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);

        var study = ToilMaker.MakeToil("MakeNewToils");
        study.tickIntervalAction = delta =>
        {
            var tradition = Studying;
            var ext = Bench.def.GetModExtension<LostStudyBench>();
            if (tradition == null || ext == null) return;
            float speed = pawn.GetStatValue(StatDefOf.ResearchSpeed);
            pawn.skills?.Learn(SkillDefOf.Intellectual, 0.1f * delta);
            pawn.GainComfortFromCellIfPossible(delta, chairsOnly: true);
            if (LostStudies.Current.Advance(tradition, speed * delta / (ext.studyHours * LostStudies.TicksPerHour))) ReadyForNextToil();
        };
        study.FailOn(() => !LostStudies.CanStudy(Bench.Map, Studying));
        study.FailOn(() => Bench.GetComp<CompPowerTrader>() is { PowerOn: false });
        study.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
        study.WithEffect(EffecterDefOf.Research, TargetIndex.A);
        study.WithProgressBar(TargetIndex.A, () => LostStudies.Current?.ProgressOf(Studying) ?? 0f);
        study.defaultCompleteMode = ToilCompleteMode.Never;
        study.activeSkill = () => SkillDefOf.Intellectual;
        yield return study;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref studying, "makersMarkStudying");
    }
}
