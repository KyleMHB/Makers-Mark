using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MakersMark;

[DefOf]
public static class MakersMarkLearnDefOf
{
    public static PrisonerInteractionModeDef MakersMark_LearnTradition;
    public static JobDef MakersMark_LearnTradition_Job;
    public static InteractionDef MakersMark_LearnTraditionTalk;

    static MakersMarkLearnDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkLearnDefOf)); }
}

/// <summary>
/// The "Learn tradition" prisoner interaction: a warden talks craft with a captured master over a few days and the colony
/// learns the master's tradition. Does nothing for a prisoner who is not a master, or whose tradition is already known.
/// </summary>
public class WorkGiver_Warden_LearnTradition : WorkGiver_Warden
{
    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!ShouldTakeCareOfPrisoner(pawn, t, forced)) return false;
        var prisoner = (Pawn)t;
        if (!Wanted(prisoner)) return false;
        if (prisoner.InMentalState)
        {
            JobFailReason.Is("PawnIsInMentalState".Translate(prisoner));
            return false;
        }
        if (!prisoner.guest.ScheduledForInteraction)
        {
            JobFailReason.Is("PrisonerInteractedTooRecently".Translate());
            return false;
        }
        return base.HasJobOnThing(pawn, t, forced);
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!ShouldTakeCareOfPrisoner(pawn, t, forced)) return null;
        var prisoner = (Pawn)t;
        if (!Wanted(prisoner) || !prisoner.guest.ScheduledForInteraction) return null;
        if ((prisoner.Downed && !prisoner.InBed()) || !prisoner.Awake()) return null;
        if (!pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking) || !pawn.CanReserve(t)) return null;
        return JobMaker.MakeJob(MakersMarkLearnDefOf.MakersMark_LearnTradition_Job, t);
    }

    /// <summary>True when the interaction is switched on, the prisoner is a master and the colony does not know their tradition yet.</summary>
    public static bool Wanted(Pawn prisoner)
    {
        if (prisoner.guest == null || !prisoner.guest.IsInteractionEnabled(MakersMarkLearnDefOf.MakersMark_LearnTradition)) return false;
        var tradition = ColonyTraditions.TraditionOf(prisoner);
        var colony = ColonyTraditions.Current;
        return tradition != null && colony != null && !colony.Knows(tradition);
    }
}

public class JobDriver_LearnTradition : JobDriver
{
    /// <summary>How many times the warden talks in one session before it counts.</summary>
    public const int TalksPerSession = 3;

    private Pawn Prisoner => (Pawn)job.targetA.Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        var mode = MakersMarkLearnDefOf.MakersMark_LearnTradition;
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOnMentalState(TargetIndex.A);
        this.FailOnNotAwake(TargetIndex.A);
        this.FailOn(() => !Prisoner.IsPrisonerOfColony || !Prisoner.guest.PrisonerIsSecure || !WorkGiver_Warden_LearnTradition.Wanted(Prisoner));
        for (int i = 0; i < TalksPerSession; i++)
        {
            yield return Toils_Interpersonal.GotoPrisoner(pawn, Prisoner, mode);
            yield return Toils_Interpersonal.WaitToBeAbleToInteract(pawn);
            yield return Toils_Interpersonal.GotoInteractablePosition(TargetIndex.A);
            yield return Toils_Interpersonal.ConvinceRecruitee(pawn, Prisoner, MakersMarkLearnDefOf.MakersMark_LearnTraditionTalk);
        }
        yield return Toils_Interpersonal.SetLastInteractTime(TargetIndex.A);
        var learn = ToilMaker.MakeToil("LearnTradition");
        learn.initAction = () => ColonyTraditions.Current?.AddSession(Prisoner);
        learn.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return learn;
    }
}

/// <summary>A button on the Factions tab that lists the traditions the colony has learned.</summary>
[HarmonyPatch(typeof(MainTabWindow_Factions), nameof(MainTabWindow_Factions.DoWindowContents))]
public static class Patch_MainTabWindow_Factions_Traditions
{
    public static void Postfix(Rect fillRect)
    {
        var colony = ColonyTraditions.Current;
        if (colony == null) return;
        var rect = new Rect(fillRect.x, fillRect.y, 280f, 30f);
        if (Widgets.ButtonText(rect, "MakersMark_KnownButton".Translate(colony.Known.Count)))
            Find.WindowStack.Add(new Dialog_KnownTraditions());
    }
}

/// <summary>Lists the traditions the colony knows, one per line.</summary>
public class Dialog_KnownTraditions : Window
{
    private Vector2 scroll;

    public Dialog_KnownTraditions()
    {
        doCloseX = true;
        doCloseButton = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = true;
    }

    public override Vector2 InitialSize => new Vector2(520f, 460f);

    public override void DoWindowContents(Rect inRect)
    {
        var title = new Rect(0f, 0f, inRect.width, 34f);
        Text.Font = GameFont.Medium;
        Widgets.Label(title, "MakersMark_KnownTitle".Translate());
        Text.Font = GameFont.Small;
        ColonyChange.DoButton(new Rect(inRect.width - 230f, 2f, 190f, 30f));
        var outRect = new Rect(0f, 40f, inRect.width, inRect.height - 40f - Window.CloseButSize.y - 8f);
        var known = ColonyTraditions.Current?.Known;
        if (known == null || known.Count == 0)
        {
            Widgets.Label(outRect, "MakersMark_KnownNone".Translate());
            return;
        }
        var view = new Rect(0f, 0f, outRect.width - 16f, known.Count * 52f);
        Widgets.BeginScrollView(outRect, ref scroll, view);
        for (int i = 0; i < known.Count; i++)
        {
            var t = known[i];
            var row = new Rect(0f, i * 52f, view.width, 50f);
            if (i % 2 == 1) Widgets.DrawLightHighlight(row);
            Widgets.Label(row.TopHalf(), t.DisplayName + ": " + t.category.Label());
            GUI.color = Color.gray;
            Widgets.Label(row.BottomHalf(), t.Describe());
            GUI.color = Color.white;
        }
        Widgets.EndScrollView();
    }
}
