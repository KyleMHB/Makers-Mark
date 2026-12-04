using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace MakersMark;

/// <summary>
/// The proving ritual: with Makers and Takers' Self-made Loved precept in the colony's primary ideoligion, the candidate can craft
/// before the colony instead of waiting for a judge. It is an alternative inside the visit stage (<see cref="QuestPart_JudgeVisit"/>),
/// so any quest that has a visit stage has it. The ritual's defs live in the 1.7/MakersAndTakers folder, which loads only with that
/// mod; this code only looks the defs up by name, so it needs neither the mod nor its assembly.
/// </summary>
public static class ProvingRitual
{
    public const string LovedName = "GearOrigin_SelfMade_Loved";
    // Not "MakersMark_..." like the other defs: the translation check reads that prefix as a Keyed key.
    public const string RitualName = "MakersMarkProvingRitual";

    /// <summary>The colony's primary ideoligion decides, as the spec recommends: it is the one the player shapes.</summary>
    public static bool ColonyHoldsLoved()
    {
        if (!ModsConfig.IdeologyActive) return false;
        var loved = DefDatabase<PreceptDef>.GetNamedSilentFail(LovedName);
        var ideo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
        return loved != null && ideo != null && ideo.HasPrecept(loved);
    }

    /// <summary>The visit stages a ritual could settle now.</summary>
    public static IEnumerable<QuestPart_JudgeVisit> OpenStages() => QuestParts.Ongoing<QuestPart_JudgeVisit>().Where(p => p.RitualOpen);

    /// <summary>The open stage whose candidate is this pawn.</summary>
    public static QuestPart_JudgeVisit StageFor(Pawn candidate) => candidate == null ? null : OpenStages().FirstOrDefault(p => p.RitualCandidate == candidate);

    /// <summary>Why the ritual cannot be held now, or null when it can.</summary>
    public static string CantHoldReason()
    {
        if (!ColonyHoldsLoved()) return "MakersMark_RitualNeedsLoved".Translate();
        if (!OpenStages().Any()) return "MakersMark_RitualNoStage".Translate();
        return null;
    }
}

/// <summary>A ritual role only the open stage's candidate can fill.</summary>
public class RitualRole_Candidate : RitualRoleColonist
{
    public override bool AppliesToPawn(Pawn p, out string reason, TargetInfo selectedTarget, LordJob_Ritual ritual = null, RitualRoleAssignments assignments = null, Precept_Ritual precept = null, bool skipReason = false)
    {
        if (!base.AppliesToPawn(p, out reason, selectedTarget, ritual, assignments, precept, skipReason)) return false;
        if (ProvingRitual.StageFor(p) != null) return true;
        if (!skipReason) reason = "MakersMark_RitualNotCandidate".Translate(p.LabelShort);
        return false;
    }
}

/// <summary>A speech-shaped ritual: the candidate presents their work to the gathered colony.</summary>
public class RitualBehaviorWorker_Proving : RitualBehaviorWorker
{
    public RitualBehaviorWorker_Proving() { }

    public RitualBehaviorWorker_Proving(RitualBehaviorDef def) : base(def) { }

    public override string CanStartRitualNow(TargetInfo target, Precept_Ritual ritual, Pawn selectedPawn = null, Dictionary<string, Pawn> forcedForRole = null) =>
        ProvingRitual.CantHoldReason() ?? base.CanStartRitualNow(target, ritual, selectedPawn, forcedForRole);

    protected override LordJob CreateLordJob(TargetInfo target, Pawn organizer, Precept_Ritual ritual, RitualObligation obligation, RitualRoleAssignments assignments) =>
        new LordJob_Joinable_Speech(target, assignments.AssignedPawns("candidate").First(), ritual, def.stages, assignments, titleSpeech: false);

    protected override void PostExecute(TargetInfo target, Pawn organizer, Precept_Ritual ritual, RitualObligation obligation, RitualRoleAssignments assignments)
    {
        var candidate = assignments.AssignedPawns("candidate").First();
        Find.LetterStack.ReceiveLetter("MakersMark_RitualBeginsLabel".Translate(), "MakersMark_RitualBeginsText".Translate(candidate.Named("CANDIDATE")) + "\n\n" + ritual.outcomeEffect.ExtraAlertParagraph(ritual), LetterDefOf.PositiveEvent, target);
    }
}

/// <summary>
/// Ritual quality sets the chance: a success outcome weighs its chance times the quality and the failure weighs its chance as it is.
/// The verdict goes to the visit stage, which completes the quest or starts the same retry as a failed visit.
/// </summary>
public class RitualOutcomeEffectWorker_Proving : RitualOutcomeEffectWorker_FromQuality
{
    public RitualOutcomeEffectWorker_Proving() { }

    public RitualOutcomeEffectWorker_Proving(RitualOutcomeEffectDef def) : base(def) { }

    public override bool SupportsAttachableOutcomeEffect => false;

    public override bool GivesDevelopmentPoints => false;

    protected override void ApplyExtraOutcome(Dictionary<Pawn, int> totalPresence, LordJob_Ritual jobRitual, RitualOutcomePossibility outcome, out string extraOutcomeDesc, ref LookTargets letterLookTargets)
    {
        extraOutcomeDesc = null;
        // The pawn in the candidate role, not the organizer: the verdict is theirs whoever started the ritual.
        var candidate = jobRitual.assignments?.FirstAssignedPawn("candidate");
        var stage = ProvingRitual.StageFor(candidate);
        if (stage == null) return;
        letterLookTargets = candidate;
        extraOutcomeDesc = (outcome.Positive ? "MakersMark_RitualVerdictSuccess" : "MakersMark_RitualVerdictFailure").Translate(candidate.LabelShort, QuestPart_JudgeVisit.RetryTicks.ToStringTicksToDays()).Resolve();
        stage.ResolveRitual(outcome.Positive);
    }
}

/// <summary>
/// Gives the colony's primary ideoligion the proving ritual once it holds Self-made Loved, since an ideoligion made before this mod
/// has no way to get one. It adds the ritual precept and fills it from its pattern. Does nothing without the ritual's defs.
/// </summary>
public sealed class ProvingRitualInstaller : GameComponent
{
    private const int Interval = 2500;

    public ProvingRitualInstaller(Game game) { }

    public override void StartedNewGame() => Install();

    public override void LoadedGame() => Install();

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % Interval == 0) Install();
    }

    /// <summary>Adds the ritual to the primary ideoligion when it holds Self-made Loved and lacks the ritual.</summary>
    public static bool Install()
    {
        var def = DefDatabase<PreceptDef>.GetNamedSilentFail(ProvingRitual.RitualName);
        if (def == null || !ProvingRitual.ColonyHoldsLoved()) return false;
        var ideo = Faction.OfPlayer.ideos.PrimaryIdeo;
        if (ideo.PreceptsListForReading.Any(p => p.def == def)) return false;
        ideo.AddPrecept(PreceptMaker.MakePrecept(def), init: true, null, def.ritualPatternBase);
        return true;
    }
}
