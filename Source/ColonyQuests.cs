using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.Grammar;

namespace MakersMark;

/// <summary>
/// The numbers and candidate rules every colony quest shares: the founding quest now, the journeyman and change quests later.
/// Keeping them in one place means a later rule changes one method.
/// </summary>
public static class MasteryRules
{
    public const int CraftingNeeded = 14;
    public const int BaseItemsNeeded = 12;
    public const int SelfMadeItemsNeeded = 8;

    /// <summary>How many Excellent-or-better items the candidate must craft in the category. Read live, so it can depend on the candidate.</summary>
    public static int ItemsNeeded(Pawn candidate) => HasSelfMade(candidate) ? SelfMadeItemsNeeded : BaseItemsNeeded;

    /// <summary>True when the pawn's own ideoligion holds Makers and Takers' Self-made meme. Looked up by defName, so neither mod is required.</summary>
    public static bool HasSelfMade(Pawn pawn)
    {
        if (!ModsConfig.IdeologyActive) return false;
        var meme = DefDatabase<MemeDef>.GetNamedSilentFail("GearOrigin_SelfMade");
        var ideo = pawn?.Ideo;
        return meme != null && ideo != null && ideo.HasMeme(meme);
    }

    /// <summary>True when the pawn may be named: a free adult colonist who can craft and is not a master already.</summary>
    public static bool IsEligibleCandidate(Pawn pawn) =>
        pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.IsFreeNonSlaveColonist && pawn.skills != null
        && pawn.DevelopmentalStage == DevelopmentalStage.Adult && !pawn.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled
        && !ColonyTraditions.IsColonyMaster(pawn);

    /// <summary>Every colonist who may be named as a candidate.</summary>
    public static List<Pawn> Candidates() => PawnsFinder.AllMaps_FreeColonists.Where(IsEligibleCandidate).ToList();

    /// <summary>The categories a colony can found a speciality in: those with a trait to pick.</summary>
    public static List<GearCategory> Categories() => GearCategories.All.Where(c => SpecialtyRoller.BonusesFor(c).Any()).ToList();

    public static bool HasCraftingSkill(Pawn pawn) => pawn?.skills != null && pawn.skills.GetSkill(SkillDefOf.Crafting).Level >= CraftingNeeded;
}

/// <summary>Finds the colony quests' parts, for the parts that read each other and the components that check them on a timer.</summary>
public static class QuestParts
{
    /// <summary>The quest's first part of the type, or null.</summary>
    public static T PartOf<T>(this Quest quest) where T : class => quest?.PartsListForReading.OfType<T>().FirstOrDefault();

    /// <summary>Every part of the type in every ongoing quest.</summary>
    public static IEnumerable<T> Ongoing<T>() where T : class =>
        Find.QuestManager.QuestsListForReading.Where(q => q.State == QuestState.Ongoing).SelectMany(q => q.PartsListForReading.OfType<T>());

    /// <summary>
    /// Calls the action on every part of the type in every ongoing quest. Works on copies of the lists and skips a quest's later
    /// parts once it has ended, since an action can end its quest or start another.
    /// </summary>
    public static void ForEachOngoing<T>(System.Action<T> action) where T : class
    {
        foreach (var quest in Find.QuestManager.QuestsListForReading.ToList())
        {
            if (quest.State != QuestState.Ongoing) continue;
            foreach (var part in quest.PartsListForReading.OfType<T>().ToList())
            {
                if (quest.State != QuestState.Ongoing) break;
                action(part);
            }
        }
    }
}

/// <summary>A quest part that offers the player a button in the Quests tab while it has something to do.</summary>
public interface IQuestAction
{
    bool QuestActionAvailable { get; }
    string QuestActionLabel { get; }
    void QuestActionInvoke();
}

/// <summary>
/// Tracks a candidate's three goals for a master: Crafting 14, enough Excellent-or-better items in the category, and one
/// Masterwork or Legendary in it. Sends <see cref="outSignal"/> once when all are met. Items carry over to a successor
/// (<see cref="SetCandidate"/>); the skill and the masterpiece are personal. Set <see cref="requireSkill"/> false for a quest
/// whose candidate is a master already.
/// </summary>
public class QuestPart_CraftingGoals : QuestPart, ICandidateHolder
{
    public string outSignal;
    public Pawn candidate;
    public GearCategory category;
    public bool requireSkill = true;
    public int items;
    public bool masterpiece;
    private bool signalled;

    public Pawn Candidate => candidate;
    public int ItemsNeeded => MasteryRules.ItemsNeeded(candidate);
    public bool SkillMet => !requireSkill || MasteryRules.HasCraftingSkill(candidate);
    public bool ItemsMet => items >= ItemsNeeded;
    public bool AllMet => SkillMet && ItemsMet && masterpiece;
    public bool Signalled => signalled;

    public override string DescriptionPart
    {
        get
        {
            var lines = new List<string>();
            lines.Add("MakersMark_QuestGoalItems".Translate(category.Label(), Mathf.Min(items, ItemsNeeded), ItemsNeeded).Resolve());
            if (requireSkill)
                lines.Add("MakersMark_QuestGoalSkill".Translate(candidate?.LabelShort ?? "?", candidate?.skills?.GetSkill(SkillDefOf.Crafting).Level ?? 0, MasteryRules.CraftingNeeded).Resolve());
            lines.Add(("MakersMark_QuestGoalMasterpiece".Translate(category.Label()) + ": " + (masterpiece ? "MakersMark_QuestDone" : "MakersMark_QuestNotYet").Translate()).Resolve());
            return string.Join("\n", lines);
        }
    }

    /// <summary>A successor continues the work: the count stays, the masterpiece does not.</summary>
    public void SetCandidate(Pawn pawn)
    {
        candidate = pawn;
        masterpiece = false;
        signalled = false;
    }

    public override void Notify_ThingsProduced(Pawn worker, List<Thing> things)
    {
        base.Notify_ThingsProduced(worker, things);
        if (worker == null || worker != candidate || worker.Faction != Faction.OfPlayer || worker.IsSlave) return;
        foreach (var thing in things)
        {
            var inner = thing.GetInnerIfMinified();
            if (inner.def == null || GearClassifier.Classify(inner.def) != category || !inner.TryGetQuality(out var quality) || quality < QualityCategory.Excellent) continue;
            items += inner.stackCount;
            if (quality >= QualityCategory.Masterwork) masterpiece = true;
        }
        Check();
    }

    /// <summary>Sends the signal once everything is met. Also called on a timer, since the skill can be reached without crafting.</summary>
    public void Check()
    {
        if (signalled || candidate == null || !AllMet) return;
        signalled = true;
        if (!outSignal.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignal));
    }

    public override void ReplacePawnReferences(Pawn replace, Pawn with)
    {
        if (candidate == replace) candidate = with;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref outSignal, "outSignal");
        Scribe_References.Look(ref candidate, "candidate");
        Scribe_Values.Look(ref category, "category");
        Scribe_Values.Look(ref requireSkill, "requireSkill", true);
        Scribe_Values.Look(ref items, "items");
        Scribe_Values.Look(ref masterpiece, "masterpiece");
        Scribe_Values.Look(ref signalled, "signalled");
    }
}

/// <summary>
/// On its signal, gives the candidate the master craftsman trait, then sends its own signal. A candidate lost by then gets nothing
/// and no signal is sent: the quest asks for a successor, whose goals bring the signal again.
/// </summary>
public class QuestPart_GrantMastery : QuestPart, ICandidateHolder
{
    public string inSignal, outSignal;
    public Pawn candidate;
    /// <summary>The master this quest made, once it has.</summary>
    public Pawn grantedTo;

    public Pawn Candidate => candidate;
    public void SetCandidate(Pawn pawn) => candidate = pawn;

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != inSignal || SuccessorRules.IsLost(candidate)) return;
        Grant(candidate);
        grantedTo = candidate;
        if (!outSignal.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignal));
    }

    /// <summary>Makes the pawn a master craftsman. Does nothing for a pawn who already is one.</summary>
    public static void Grant(Pawn pawn)
    {
        var trait = MakersMarkTraitDefOf.MakersMark_MasterCraftsman;
        if (pawn?.story?.traits == null || trait == null || pawn.story.traits.HasTrait(trait)) return;
        pawn.story.traits.GainTrait(new Trait(trait, 0, true));
    }

    public override void ReplacePawnReferences(Pawn replace, Pawn with)
    {
        if (candidate == replace) candidate = with;
        if (grantedTo == replace) grantedTo = with;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
        Scribe_Values.Look(ref outSignal, "outSignal");
        Scribe_References.Look(ref candidate, "candidate");
        Scribe_References.Look(ref grantedTo, "grantedTo");
    }
}

/// <summary>
/// The founding's last step. On its signal the founding becomes pending and the trait picker opens; closing the picker leaves
/// it pending, and the Quests tab button reopens it. Picking a trait founds the colony's speciality and completes the quest;
/// declining fails it, takes back the master trait this quest gave and starts a new founding quest.
/// </summary>
public class QuestPart_ChooseSpeciality : QuestPart, IQuestAction, ICandidateHolder
{
    public string inSignal;
    public Pawn candidate;
    public GearCategory category;
    /// <summary>True for the change quest: the candidate is a master already, and declining keeps the current speciality instead of starting a founding quest.</summary>
    public bool change;
    private bool pending;

    public bool Pending => pending;
    public Pawn Candidate => candidate;
    public void SetCandidate(Pawn pawn) => candidate = pawn;

    public bool QuestActionAvailable => pending && quest != null && quest.State == QuestState.Ongoing;
    public string QuestActionLabel => "MakersMark_QuestChooseTrait".Translate();
    public void QuestActionInvoke() => Open();

    /// <summary>
    /// True when the pick can be made: in a quest that makes a master, only while the master it made (the candidate) is alive and
    /// still the colony's, as the spec recommends. The change quest makes none, so the colony can always pick there.
    /// </summary>
    public bool CanChoose => quest.PartOf<QuestPart_GrantMastery>() == null || (!SuccessorRules.IsLost(candidate) && ColonyTraditions.IsColonyMaster(candidate));

    public override string DescriptionPart => !pending ? null
        : CanChoose ? "MakersMark_QuestChoosePending".Translate(category.Label()).Resolve()
        : "MakersMark_QuestChooseNoMaster".Translate(candidate?.LabelShort ?? "?", category.Label()).Resolve();

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);
        if (signal.tag != inSignal) return;
        pending = true;
        Open();
    }

    /// <summary>Opens the picker for a pending founding.</summary>
    public void Open()
    {
        if (!pending || Find.WindowStack.IsOpen<Dialog_ChooseSpeciality>()) return;
        Find.WindowStack.Add(new Dialog_ChooseSpeciality(this));
    }

    /// <summary>Founds the speciality with the picked trait and completes the quest.</summary>
    public Tradition Choose(CraftBonusDef bonus)
    {
        if (!pending || !CanChoose) return null;
        var tradition = ColonyTraditions.Current?.Found(category, bonus);
        if (tradition == null) return null;
        pending = false;
        quest.End(QuestEndOutcome.Success);
        return tradition;
    }

    /// <summary>Gives up the category: the quest fails and a new founding quest is offered from nothing.</summary>
    public void Decline()
    {
        if (!pending) return;
        pending = false;
        if (change)
        {
            quest.End(QuestEndOutcome.Fail, sendLetter: false);
            return;
        }
        var trait = MakersMarkTraitDefOf.MakersMark_MasterCraftsman;
        var held = candidate?.story?.traits?.GetTrait(trait);
        if (held != null) candidate.story.traits.RemoveTrait(held);
        quest.End(QuestEndOutcome.Fail, sendLetter: false);
        Verse.Current.Game.GetComponent<ColonyQuestOffer>()?.OfferFounding();
    }

    public override void ReplacePawnReferences(Pawn replace, Pawn with)
    {
        if (candidate == replace) candidate = with;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref inSignal, "inSignal");
        Scribe_References.Look(ref candidate, "candidate");
        Scribe_Values.Look(ref category, "category");
        Scribe_Values.Look(ref change, "change");
        Scribe_Values.Look(ref pending, "pending");
    }
}

/// <summary>The founding quest's script: the goals, the grant and the pick, wired by signals. The slate holds "candidate" and "category".</summary>
public class QuestNode_Root_Founding : QuestNode
{
    protected override bool TestRunInt(Slate slate) => slate.Exists("candidate") && slate.Exists("category");

    protected override void RunInt()
    {
        var quest = QuestGen.quest;
        var slate = QuestGen.slate;
        var candidate = slate.Get<Pawn>("candidate");
        var category = slate.Get<GearCategory>("category");
        string goalsMet = QuestGen.GenerateNewSignal("GoalsMet"), judged = QuestGen.GenerateNewSignal("Judged"), mastered = QuestGen.GenerateNewSignal("Mastered");
        quest.AddPart(new QuestPart_CraftingGoals { outSignal = goalsMet, candidate = candidate, category = category });
        quest.AddPart(new QuestPart_JudgeVisit { inSignal = goalsMet, outSignal = judged, category = category });
        quest.AddPart(new QuestPart_GrantMastery { inSignal = judged, outSignal = mastered, candidate = candidate });
        quest.AddPart(new QuestPart_ChooseSpeciality { inSignal = mastered, candidate = candidate, category = category });
        quest.AddPart(new QuestPart_Successor { candidate = candidate, rule = SuccessorRule.Eligible });
        // The def's rule text refers to these as [categoryLabel] and [candidateName].
        QuestGen.AddQuestNameRules(new List<Rule> { new Rule_String("categoryLabel", category.Label()) });
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("categoryLabel", category.Label()), new Rule_String("candidateName", candidate.LabelShort) });
    }
}

/// <summary>
/// Offers the founding quest once per save: on the first day of a new game and on the first load of a save the mod was added
/// to. It is a letter, so it cannot be missed. Also checks the goals on a timer, for the skill.
/// </summary>
public sealed class ColonyQuestOffer : GameComponent
{
    private bool offered;

    public ColonyQuestOffer(Game game) { }

    public static ColonyQuestOffer Current => Verse.Current.Game?.GetComponent<ColonyQuestOffer>();

    public bool Offered => offered;

    public override void StartedNewGame() => OfferOnce();

    public override void LoadedGame() => OfferOnce();

    private void OfferOnce()
    {
        if (offered) return;
        OfferFounding();
    }

    /// <summary>Sends the letter that lets the player pick a category and a candidate for a founding quest.</summary>
    public void OfferFounding()
    {
        offered = true;
        var letter = (ChoiceLetter_FoundingOffer)LetterMaker.MakeLetter("MakersMark_FoundingLetterLabel".Translate(), "MakersMark_FoundingLetterText".Translate(), MakersMarkLetterDefOf.MakersMark_FoundingOffer);
        Find.LetterStack.ReceiveLetter(letter);
    }

    /// <summary>Starts a founding quest for the candidate in the category.</summary>
    public Quest StartFounding(Pawn candidate, GearCategory category)
    {
        var slate = new Slate();
        slate.Set("candidate", candidate);
        slate.Set("category", category);
        return QuestUtility.GenerateQuestAndMakeAvailable(MakersMarkQuestDefOf.MakersMark_Founding, slate);
    }

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 250 != 0) return;
        QuestParts.ForEachOngoing<QuestPart_CraftingGoals>(goals => goals.Check());
    }

    public override void ExposeData() => Scribe_Values.Look(ref offered, "offered");
}

[DefOf]
public static class MakersMarkQuestDefOf
{
    public static QuestScriptDef MakersMark_Founding;
    static MakersMarkQuestDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkQuestDefOf));
}

[DefOf]
public static class MakersMarkLetterDefOf
{
    public static LetterDef MakersMark_FoundingOffer;
    static MakersMarkLetterDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkLetterDefOf));
}

/// <summary>The letter that stays in the stack until the player starts a founding quest from it.</summary>
public class ChoiceLetter_FoundingOffer : ChoiceLetter
{
    public override bool CanDismissWithRightClick => false;

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            yield return new DiaOption("MakersMark_FoundingChoose".Translate()) { action = Open, resolveTree = true };
            yield return Option_Postpone;
        }
    }

    public void Open() => Find.WindowStack.Add(new Dialog_FoundingOffer(MasteryRules.Candidates(), MasteryRules.Categories(), (pawn, category) =>
    {
        ColonyQuestOffer.Current?.StartFounding(pawn, category);
        Find.LetterStack.RemoveLetter(this);
    }));
}

/// <summary>Shows the pending founding's button under the quest, in the Quests tab.</summary>
[HarmonyPatch(typeof(MainTabWindow_Quests), "DoAcceptButton")]
public static class Patch_MainTabWindow_Quests_ActionButton
{
    public static void Postfix(Quest ___selected, Rect innerRect, ref float curY)
    {
        if (___selected == null) return;
        foreach (var part in ___selected.PartsListForReading)
        {
            if (part is not IQuestAction action || !action.QuestActionAvailable) continue;
            if (Widgets.ButtonText(new Rect(innerRect.x, curY, 220f, 36f), action.QuestActionLabel)) action.QuestActionInvoke();
            curY += 42f;
        }
    }
}
