using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace MakersMark;

/// <summary>Where a visiting judge comes from, in the order the colony prefers them.</summary>
public enum JudgeKind
{
    /// <summary>A master craftsman of a non-hostile specialist faction.</summary>
    Master,
    /// <summary>An elder of a non-hostile faction.</summary>
    Elder,
    /// <summary>A traveller with no faction, so the quest can finish when every faction is hostile.</summary>
    Wanderer,
}

public enum JudgeVisitState
{
    /// <summary>Not started: waiting for the start signal.</summary>
    Idle,
    /// <summary>A visit failed or could not start; the next one begins at <see cref="QuestPart_JudgeVisit.retryAtTick"/>.</summary>
    Waiting,
    /// <summary>The judge is on the map.</summary>
    Visiting,
    /// <summary>The judge left satisfied; the success signal was sent.</summary>
    Done,
}

/// <summary>
/// A self-contained quest stage: a judge visits the colony for a few days. Send <see cref="inSignal"/> to start it. It sends
/// <see cref="outSignal"/> once when the judge leaves satisfied, and <see cref="outSignalFailed"/> (optional) each time a visit
/// fails. A failed visit (the judge dies, is attacked until hostile, is captured, or leaves early, for instance because of a
/// siege) is not the end: the stage waits <see cref="RetryTicks"/> and a new judge comes. It never fails the quest.
/// The change quest and the proving ritual alternative wire to these two signals, nothing else.
/// </summary>
public class QuestPart_JudgeVisit : QuestPart
{
    public const int VisitTicks = 3 * GenDate.TicksPerDay;
    public const int RetryTicks = 15 * GenDate.TicksPerDay;
    /// <summary>When no map or no spot is available, try again this soon.</summary>
    public const int NoMapRetryTicks = GenDate.TicksPerDay / 4;

    public string inSignal, outSignal, outSignalFailed;
    public GearCategory category;
    public JudgeVisitState state;
    public int retryAtTick, visitStartTick;
    /// <summary>A failed proving ritual shuts the ritual until this tick, the same cooldown as a failed visit.</summary>
    public int ritualBlockedUntilTick;
    public Pawn judge;
    public JudgeKind kind;

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            foreach (var target in base.QuestLookTargets) yield return target;
            if (state == JudgeVisitState.Visiting && judge != null) yield return judge;
        }
    }

    /// <summary>The stage's candidate, read from the quest's goals part so a successor is followed automatically.</summary>
    public Pawn RitualCandidate => quest?.PartsListForReading.OfType<QuestPart_CraftingGoals>().FirstOrDefault()?.candidate;

    /// <summary>True while a proving ritual could take the place of the visit: the goals are met, the stage is open and no failed ritual is cooling down.</summary>
    public bool RitualOpen => quest != null && quest.State == QuestState.Ongoing && (state == JudgeVisitState.Visiting || state == JudgeVisitState.Waiting)
        && Find.TickManager.TicksGame >= ritualBlockedUntilTick && RitualCandidate != null;

    public override string DescriptionPart
    {
        get
        {
            string ritual = RitualOpen && ProvingRitual.ColonyHoldsLoved() ? "MakersMark_QuestRitualOpen".Translate(RitualCandidate.LabelShort).Resolve() : null;
            string visit = VisitDescription();
            return visit == null ? ritual : ritual == null ? visit : visit + "\n" + ritual;
        }
    }

    private string VisitDescription()
    {
        switch (state)
        {
            case JudgeVisitState.Visiting:
                return "MakersMark_QuestJudgeVisiting".Translate(judge?.LabelShort ?? "?", category.Label()).Resolve();
            case JudgeVisitState.Waiting:
                return "MakersMark_QuestJudgeWaiting".Translate(Mathf.Max(0, retryAtTick - Find.TickManager.TicksGame).ToStringTicksToPeriod()).Resolve();
            default:
                return null;
        }
    }

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != inSignal || state != JudgeVisitState.Idle) return;
        Begin();
    }

    /// <summary>Brings a judge, or tries again later when there is no map or no way in.</summary>
    public void Begin()
    {
        var map = Find.AnyPlayerHomeMap;
        if (map == null || !JudgeVisits.TryBring(map, category, VisitTicks, out var pawn, out var picked))
        {
            Wait(NoMapRetryTicks);
            return;
        }
        judge = pawn;
        kind = picked;
        visitStartTick = Find.TickManager.TicksGame;
        state = JudgeVisitState.Visiting;
    }

    private void Wait(int ticks)
    {
        judge = null;
        state = JudgeVisitState.Waiting;
        retryAtTick = Find.TickManager.TicksGame + ticks;
    }

    /// <summary>Called on a timer: starts the retry when due and judges how the visit is going.</summary>
    public void Review()
    {
        int now = Find.TickManager.TicksGame;
        if (state == JudgeVisitState.Waiting && now >= retryAtTick) Begin();
        if (state != JudgeVisitState.Visiting) return;
        if (judge == null || judge.Dead || judge.Destroyed || judge.Discarded || judge.IsPrisoner || judge.HostileTo(Faction.OfPlayer))
        {
            Fail();
            return;
        }
        if (judge.Spawned) return;
        // The judge walked off the map: satisfied after the full stay, otherwise they left early.
        if (now - visitStartTick >= VisitTicks) Succeed();
        else Fail();
    }

    /// <summary>
    /// The proving ritual's verdict, standing in for the judge's. Success completes the stage as a satisfied judge would; failure costs
    /// the same <see cref="RetryTicks"/> as a failed visit, after which a judge comes. A judge still on the map is left to go home.
    /// </summary>
    public void ResolveRitual(bool success)
    {
        if (state == JudgeVisitState.Done) return;
        if (success)
        {
            state = JudgeVisitState.Done;
            Messages.Message("MakersMark_RitualSatisfied".Translate(RitualCandidate?.LabelShort ?? "?"), MessageTypeDefOf.PositiveEvent, historical: false);
            if (!outSignal.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignal));
            return;
        }
        Messages.Message("MakersMark_RitualFailed".Translate(RetryTicks.ToStringTicksToDays()), MessageTypeDefOf.NegativeEvent, historical: false);
        Wait(RetryTicks);
        ritualBlockedUntilTick = retryAtTick;
        if (!outSignalFailed.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignalFailed));
    }

    private void Succeed()
    {
        state = JudgeVisitState.Done;
        Messages.Message("MakersMark_JudgeSatisfied".Translate(judge.LabelShort), MessageTypeDefOf.PositiveEvent, historical: false);
        if (!outSignal.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignal));
    }

    private void Fail()
    {
        Messages.Message("MakersMark_JudgeVisitFailed".Translate(RetryTicks.ToStringTicksToDays()), judge != null && judge.Spawned ? new LookTargets(judge) : LookTargets.Invalid, MessageTypeDefOf.NegativeEvent, historical: false);
        Wait(RetryTicks);
        if (!outSignalFailed.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignalFailed));
    }

    public override void ReplacePawnReferences(Pawn replace, Pawn with)
    {
        if (judge == replace) judge = with;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
        Scribe_Values.Look(ref outSignal, "outSignal");
        Scribe_Values.Look(ref outSignalFailed, "outSignalFailed");
        Scribe_Values.Look(ref category, "category");
        Scribe_Values.Look(ref state, "state");
        Scribe_Values.Look(ref retryAtTick, "retryAtTick");
        Scribe_Values.Look(ref visitStartTick, "visitStartTick");
        Scribe_Values.Look(ref ritualBlockedUntilTick, "ritualBlockedUntilTick");
        Scribe_Values.Look(ref kind, "kind");
        Scribe_References.Look(ref judge, "judge");
    }
}

/// <summary>Picks and brings judges. Separate from the quest part so the choice can be read and tested on its own.</summary>
public static class JudgeVisits
{
    /// <summary>The judge's kind with the factions to draw from, by the spec's order: master, elder, then a wanderer.</summary>
    public static JudgeKind PickKind(out List<Faction> factions)
    {
        var friendly = Find.FactionManager.AllFactionsListForReading.Where(f => MakersMarkWorld.CanSpecialise(f) && !f.defeated && !f.HostileTo(Faction.OfPlayer)).ToList();
        var withMasters = friendly.Where(f => FreeMasters.Of(f).Any()).ToList();
        if (withMasters.Count > 0)
        {
            factions = withMasters;
            return JudgeKind.Master;
        }
        factions = friendly.Where(f => f.RandomPawnKind() != null).ToList();
        return factions.Count > 0 ? JudgeKind.Elder : JudgeKind.Wanderer;
    }

    /// <summary>Makes the judge and sends them to visit for <paramref name="ticks"/>. False when nobody can come.</summary>
    public static bool TryBring(Map map, GearCategory category, int ticks, out Pawn judge, out JudgeKind kind)
    {
        judge = null;
        kind = PickKind(out var factions);
        if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map) && map.reachability.CanReachColony(c), map, CellFinder.EdgeRoadChance_Neutral, out var edge)) return false;
        Faction faction = null;
        bool fromWorld = false;
        switch (kind)
        {
            case JudgeKind.Master:
                faction = factions.RandomElement();
                judge = FreeMasters.Of(faction).RandomElement();
                fromWorld = true;
                break;
            case JudgeKind.Elder:
                faction = factions.RandomElement();
                judge = Generate(faction.RandomPawnKind(), faction);
                break;
            default:
                judge = Generate(PawnKindDefOf.Villager, null);
                break;
        }
        if (judge == null) return false;
        if (fromWorld) Find.WorldPawns.RemovePawn(judge);
        GenSpawn.Spawn(judge, edge, map);
        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(judge, out var spot)) spot = CellFinder.RandomCell(map);
        // No gifts: the judge comes to judge. An empty list overrides the vanilla gift roll.
        var job = new LordJob_VisitColony(faction, spot, ticks) { gifts = new List<Thing>() };
        LordMaker.MakeNewLord(faction, job, map, new[] { judge });
        Find.LetterStack.ReceiveLetter("MakersMark_JudgeArrivesLabel".Translate(), ArrivalText(judge, faction, kind, category), LetterDefOf.PositiveEvent, judge);
        return true;
    }

    private static string ArrivalText(Pawn judge, Faction faction, JudgeKind kind, GearCategory category) => kind switch
    {
        JudgeKind.Master => "MakersMark_JudgeArrivesMaster".Translate(judge.LabelShort, faction.Name, category.Label()).Resolve(),
        JudgeKind.Elder => "MakersMark_JudgeArrivesElder".Translate(judge.LabelShort, faction.Name, category.Label()).Resolve(),
        _ => "MakersMark_JudgeArrivesWanderer".Translate(judge.LabelShort, category.Label()).Resolve(),
    };

    private static Pawn Generate(PawnKindDef kind, Faction faction) =>
        PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
            canGeneratePawnRelations: false, fixedBiologicalAge: 62f, fixedChronologicalAge: 62f));
}

/// <summary>Reviews running visits on a timer. A quest part has no tick of its own.</summary>
public sealed class JudgeVisitReview : GameComponent
{
    private const int Interval = 250;

    public JudgeVisitReview(Game game) { }

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % Interval != 0) return;
        foreach (var quest in Find.QuestManager.QuestsListForReading)
        {
            if (quest.State != QuestState.Ongoing) continue;
            foreach (var part in quest.PartsListForReading)
                if (part is QuestPart_JudgeVisit visit) visit.Review();
        }
    }
}
