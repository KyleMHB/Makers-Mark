using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.Grammar;

namespace MakersMark;

/// <summary>
/// The change quest's rules: a colony master builds a body of work and a masterpiece in a category (the current one too), a judge
/// visits, and the player picks a new trait, which founds the next version of the colony's speciality. It can start no sooner than
/// a year after the colony last founded one, and it makes no master. Failing or declining keeps the current speciality.
/// </summary>
public static class ColonyChange
{
    public const int CooldownTicks = GenDate.TicksPerYear;

    /// <summary>The tick the change quest can first be started, or null before the colony has a speciality.</summary>
    public static int? AvailableAtTick
    {
        get
        {
            var colony = ColonyTraditions.Current;
            return colony?.Speciality == null ? null : colony.lastFoundedTick + CooldownTicks;
        }
    }

    /// <summary>The running change quest, if any.</summary>
    public static Quest Active => Find.QuestManager?.QuestsListForReading.FirstOrDefault(q => q.root == MakersMarkChangeQuestDefOf.MakersMark_Change && q.State == QuestState.Ongoing);

    /// <summary>Why a change quest cannot start now, as text for the player, or null when it can.</summary>
    public static string WhyNot()
    {
        var available = AvailableAtTick;
        if (available == null) return "MakersMark_ChangeNoSpeciality".Translate().Resolve();
        if (Active != null) return "MakersMark_ChangeRunning".Translate().Resolve();
        int wait = available.Value - Find.TickManager.TicksGame;
        if (wait > 0) return "MakersMark_ChangeTooSoon".Translate(wait.ToStringTicksToPeriod()).Resolve();
        if (SuccessorRules.Candidates(SuccessorRule.ColonyMaster).Count == 0) return "MakersMark_ChangeNoMaster".Translate().Resolve();
        return null;
    }

    /// <summary>Starts a change quest for the colony master in the category. Null when it cannot start or the candidate is not a colony master.</summary>
    public static Quest Start(Pawn candidate, GearCategory category)
    {
        if (WhyNot() != null || !SuccessorRules.IsEligible(candidate, SuccessorRule.ColonyMaster) || !MasteryRules.Categories().Contains(category)) return null;
        var slate = new Slate();
        slate.Set("candidate", candidate);
        slate.Set("category", category);
        // The letter that offered it has done its job.
        foreach (var letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_ChangeOffer>().ToList()) Find.LetterStack.RemoveLetter(letter);
        return QuestUtility.GenerateQuestAndMakeAvailable(MakersMarkChangeQuestDefOf.MakersMark_Change, slate);
    }

    /// <summary>Opens the dialog that names the master and the category. Says why instead when the quest cannot start.</summary>
    public static void OpenOffer()
    {
        var reason = WhyNot();
        if (reason != null)
        {
            Messages.Message(reason, MessageTypeDefOf.RejectInput, historical: false);
            return;
        }
        Find.WindowStack.Add(new Dialog_FoundingOffer(SuccessorRules.Candidates(SuccessorRule.ColonyMaster), MasteryRules.Categories(), (pawn, category) => Start(pawn, category),
            "MakersMark_ChangeDialogTitle".Translate(), "MakersMark_ChangeNoCandidate".Translate()));
    }

    /// <summary>The button on the colony's speciality window. Disabled, with the reason as its tooltip, until the quest can start.</summary>
    public static void DoButton(Rect rect)
    {
        var reason = WhyNot();
        if (Widgets.ButtonText(rect, "MakersMark_ChangeButton".Translate(), active: reason == null)) OpenOffer();
        if (reason != null) TooltipHandler.TipRegion(rect, reason);
    }
}

[DefOf]
public static class MakersMarkChangeQuestDefOf
{
    public static QuestScriptDef MakersMark_Change;
    public static LetterDef MakersMark_ChangeOffer;
    static MakersMarkChangeQuestDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkChangeQuestDefOf));
}

/// <summary>The change quest's script: the goals without the skill, a visit and the pick, wired by signals. The slate holds "candidate" (a colony master) and "category".</summary>
public class QuestNode_Root_Change : QuestNode
{
    protected override bool TestRunInt(Slate slate) => slate.Exists("candidate") && slate.Exists("category");

    protected override void RunInt()
    {
        var quest = QuestGen.quest;
        var slate = QuestGen.slate;
        var candidate = slate.Get<Pawn>("candidate");
        var category = slate.Get<GearCategory>("category");
        string goalsMet = QuestGen.GenerateNewSignal("GoalsMet"), judged = QuestGen.GenerateNewSignal("Judged");
        quest.AddPart(new QuestPart_CraftingGoals { outSignal = goalsMet, candidate = candidate, category = category, requireSkill = false });
        quest.AddPart(new QuestPart_JudgeVisit { inSignal = goalsMet, outSignal = judged, category = category });
        quest.AddPart(new QuestPart_ChooseSpeciality { inSignal = judged, candidate = candidate, category = category, change = true });
        quest.AddPart(new QuestPart_Successor { candidate = candidate, rule = SuccessorRule.ColonyMaster });
        QuestGen.AddQuestNameRules(new List<Rule> { new Rule_String("categoryLabel", category.Label()) });
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("categoryLabel", category.Label()), new Rule_String("candidateName", candidate.LabelShort) });
    }
}

/// <summary>The letter that tells the player the colony can change its speciality now. Starting the quest removes it; the player can dismiss it too, since the Quests tab and the speciality window offer the same.</summary>
public class ChoiceLetter_ChangeOffer : ChoiceLetter
{
    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            yield return new DiaOption("MakersMark_ChangeChoose".Translate()) { action = ColonyChange.OpenOffer, resolveTree = true };
            yield return Option_Postpone;
        }
    }
}

/// <summary>Sends the change letter once a year after each founding has passed.</summary>
public sealed class ColonyChangeWatch : GameComponent
{
    private int offeredFor = -1;

    public ColonyChangeWatch(Game game) { }

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 2500 != 0) return;
        var colony = ColonyTraditions.Current;
        if (colony?.Speciality == null || offeredFor == colony.lastFoundedTick || ColonyChange.WhyNot() != null) return;
        offeredFor = colony.lastFoundedTick;
        Find.LetterStack.ReceiveLetter(LetterMaker.MakeLetter("MakersMark_ChangeLetterLabel".Translate(), "MakersMark_ChangeLetterText".Translate(), MakersMarkChangeQuestDefOf.MakersMark_ChangeOffer));
    }

    public override void ExposeData() => Scribe_Values.Look(ref offeredFor, "offeredFor", -1);
}

/// <summary>Offers the change quest in the Quests tab, under a finished founding or change quest.</summary>
[HarmonyLib.HarmonyPatch(typeof(MainTabWindow_Quests), "DoAcceptButton")]
public static class Patch_MainTabWindow_Quests_ChangeButton
{
    public static void Postfix(Quest ___selected, Rect innerRect, ref float curY)
    {
        if (___selected == null || ___selected.State != QuestState.EndedSuccess) return;
        if (___selected.root != MakersMarkQuestDefOf.MakersMark_Founding && ___selected.root != MakersMarkChangeQuestDefOf.MakersMark_Change) return;
        ColonyChange.DoButton(new Rect(innerRect.x, curY, 220f, 36f));
        curY += 42f;
    }
}
