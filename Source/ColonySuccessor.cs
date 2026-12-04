using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MakersMark;

/// <summary>Who may be named as a successor. A quest stores its rule, so the founding and journeyman quests (Eligible) and the change quest (ColonyMaster) share one flow.</summary>
public enum SuccessorRule
{
    /// <summary>A free adult colonist who can craft and is not a master yet, as for a new candidate.</summary>
    Eligible,
    /// <summary>A free adult colonist who is already a colony master, for a quest that does not make a master.</summary>
    ColonyMaster,
}

public static class SuccessorRules
{
    public static bool IsEligible(Pawn pawn, SuccessorRule rule) => rule switch
    {
        SuccessorRule.ColonyMaster => pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.IsFreeNonSlaveColonist && pawn.skills != null
            && pawn.DevelopmentalStage == DevelopmentalStage.Adult && ColonyTraditions.IsColonyMaster(pawn),
        _ => MasteryRules.IsEligibleCandidate(pawn),
    };

    public static List<Pawn> Candidates(SuccessorRule rule) => PawnsFinder.AllMaps_FreeColonists.Where(p => IsEligible(p, rule)).ToList();

    /// <summary>True when the candidate can no longer do the quest's work: dead, kidnapped, or no longer a free colonist of the player's faction (banished, left, enslaved, imprisoned).</summary>
    public static bool IsLost(Pawn pawn) =>
        pawn == null || pawn.Dead || pawn.Destroyed || pawn.Discarded || pawn.IsKidnapped() || pawn.Faction != Faction.OfPlayer || pawn.IsPrisoner || pawn.IsSlave;
}

/// <summary>A quest part that holds the quest's candidate, so a successor can be swapped in everywhere at once.</summary>
public interface ICandidateHolder
{
    Pawn Candidate { get; }
    void SetCandidate(Pawn pawn);
}

/// <summary>
/// Asks for a successor when the quest's candidate is lost, and lets the player switch candidate at any time. Naming one calls
/// <see cref="ICandidateHolder.SetCandidate"/> on every part of the quest that holds the candidate: the item count stays, while
/// Crafting 14 and the masterpiece are the successor's own. A rescued candidate is not restored; the player can name them again.
/// This holds after the goals are met too: the goals reopen for the successor and a visit in progress ends. Once the quest has
/// granted mastery, or its pick is waiting, there is nothing left to hand over, so it is left alone.
/// </summary>
public class QuestPart_Successor : QuestPart, IQuestAction, ICandidateHolder
{
    public Pawn candidate;
    public SuccessorRule rule;
    private bool pending;
    private bool waitingForMaster;

    public Pawn Candidate => candidate;
    public bool Pending => pending;

    /// <summary>
    /// True when the candidate is lost and nobody can be named: a change quest needs a colony master and the colony has none. The
    /// quest waits rather than failing, and asks again once there is one.
    /// </summary>
    public bool Paused => pending && SuccessorRules.Candidates(rule).All(p => p == candidate);

    /// <summary>True once the quest has made its master, or its pick is waiting: the candidate's part is over.</summary>
    private bool Settled => quest.PartOf<QuestPart_GrantMastery>()?.grantedTo != null || quest.PartOf<QuestPart_ChooseSpeciality>()?.Pending == true;

    public bool QuestActionAvailable => quest != null && quest.State == QuestState.Ongoing && !Settled && !Paused;
    public string QuestActionLabel => (pending ? "MakersMark_SuccessorButtonLost" : "MakersMark_SuccessorButtonSwitch").Translate();
    public void QuestActionInvoke() => Open();

    public override string DescriptionPart => Paused ? "MakersMark_SuccessorPaused".Translate(candidate?.LabelShort ?? "?").Resolve() : pending ? "MakersMark_SuccessorPending".Translate(candidate?.LabelShort ?? "?").Resolve() : null;

    /// <summary>Marks the quest as asking for a successor if its candidate has been lost. Called on a timer by <see cref="ColonyQuestWatch"/>.</summary>
    public void Review()
    {
        if (quest == null || quest.State != QuestState.Ongoing || Settled) return;
        if (pending)
        {
            // A master has appeared since the quest paused: ask for a successor now.
            if (waitingForMaster && !Paused)
            {
                waitingForMaster = false;
                Find.LetterStack.ReceiveLetter("MakersMark_SuccessorLetterLabel".Translate(), "MakersMark_SuccessorLetterText".Translate(candidate?.LabelShort ?? "?"), LetterDefOf.NegativeEvent, lookTargets: null, quest: quest);
                Open();
            }
            return;
        }
        if (!SuccessorRules.IsLost(candidate)) return;
        pending = true;
        if (Paused)
        {
            waitingForMaster = true;
            Find.LetterStack.ReceiveLetter("MakersMark_SuccessorLetterLabel".Translate(), "MakersMark_SuccessorPausedLetterText".Translate(candidate?.LabelShort ?? "?"), LetterDefOf.NegativeEvent, lookTargets: null, quest: quest);
            return;
        }
        Find.LetterStack.ReceiveLetter("MakersMark_SuccessorLetterLabel".Translate(), "MakersMark_SuccessorLetterText".Translate(candidate?.LabelShort ?? "?"), LetterDefOf.NegativeEvent, lookTargets: null, quest: quest);
        Open();
    }

    /// <summary>Opens the dialog that lists who can be named.</summary>
    public void Open()
    {
        if (!QuestActionAvailable || Find.WindowStack.IsOpen<Dialog_NameSuccessor>()) return;
        var title = (pending ? "MakersMark_SuccessorDialogLost" : "MakersMark_SuccessorDialogSwitch").Translate(candidate?.LabelShort ?? "?");
        Find.WindowStack.Add(new Dialog_NameSuccessor(title, SuccessorRules.Candidates(rule).Where(p => p != candidate).ToList(), Appoint));
    }

    /// <summary>Hands the quest to the pawn. Ignored if they do not meet the quest's rule.</summary>
    public bool Appoint(Pawn pawn)
    {
        if (quest == null || quest.State != QuestState.Ongoing || Settled || !SuccessorRules.IsEligible(pawn, rule)) return false;
        foreach (var holder in quest.PartsListForReading.OfType<ICandidateHolder>().ToList()) holder.SetCandidate(pawn);
        pending = false;
        waitingForMaster = false;
        return true;
    }

    public void SetCandidate(Pawn pawn) => candidate = pawn;

    public override void ReplacePawnReferences(Pawn replace, Pawn with)
    {
        if (candidate == replace) candidate = with;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref candidate, "candidate");
        Scribe_Values.Look(ref rule, "rule");
        Scribe_Values.Look(ref pending, "pending");
        Scribe_Values.Look(ref waitingForMaster, "waitingForMaster");
    }
}

/// <summary>Checks on a timer whether any colony quest's candidate was lost.</summary>
public sealed class ColonyQuestWatch : GameComponent
{
    public ColonyQuestWatch(Game game) { }

    public static ColonyQuestWatch Current => Verse.Current.Game?.GetComponent<ColonyQuestWatch>();

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 250 != 0) return;
        QuestParts.ForEachOngoing<QuestPart_Successor>(part => part.Review());
    }
}

/// <summary>Lists the colonists who can be named as the candidate's successor.</summary>
public class Dialog_NameSuccessor : Window
{
    private readonly TaggedString title;
    private readonly List<Pawn> candidates;
    private readonly Func<Pawn, bool> onConfirm;
    private Pawn selected;
    private Vector2 scroll;

    public Dialog_NameSuccessor(TaggedString title, List<Pawn> candidates, Func<Pawn, bool> onConfirm)
    {
        this.title = title;
        this.candidates = candidates;
        this.onConfirm = onConfirm;
        doCloseX = true;
        absorbInputAroundWindow = false;
        forcePause = true;
    }

    public override Vector2 InitialSize => new Vector2(420f, 480f);

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), title);
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(0f, 38f, inRect.width, 44f), "MakersMark_SuccessorDialogText".Translate());
        var outRect = new Rect(0f, 88f, inRect.width, inRect.height - 88f - 48f);
        if (candidates.Count == 0)
        {
            Widgets.Label(outRect, "MakersMark_SuccessorNoCandidate".Translate());
        }
        else
        {
            var view = new Rect(0f, 0f, outRect.width - 16f, candidates.Count * 30f);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            for (int i = 0; i < candidates.Count; i++)
            {
                var pawn = candidates[i];
                var row = new Rect(0f, i * 30f, view.width, 28f);
                if (selected == pawn) Widgets.DrawHighlightSelected(row);
                else if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
                Widgets.Label(row, pawn.LabelShortCap + " (" + pawn.skills.GetSkill(SkillDefOf.Crafting).Level + ")");
                if (Widgets.ButtonInvisible(row)) selected = pawn;
            }
            Widgets.EndScrollView();
        }
        if (Widgets.ButtonText(new Rect(inRect.width - 160f, inRect.height - 40f, 160f, 36f), "MakersMark_SuccessorConfirm".Translate()) && selected != null && onConfirm(selected))
            Close();
    }
}
