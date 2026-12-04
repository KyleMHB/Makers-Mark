using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace MakersMark;

/// <summary>
/// The colony's limit on masters. Quest-made masters and recruited foreign masters share it, so recruiting and training compete
/// for the same places. Only the journeyman quest checks it; the founding quest is never blocked.
/// </summary>
public static class MasterCap
{
    public const int Max = 3;

    /// <summary>Living colony masters, however they became one.</summary>
    public static int Count() => PawnsFinder.AllMaps_FreeColonists.Count(ColonyTraditions.IsColonyMaster);

    public static bool HasRoom => Count() < Max;
}

/// <summary>
/// The journeyman quest's script: the founding quest's goals and candidate rules without the visit or the pick. When the goals
/// are met the candidate becomes a master and the quest ends; the colony keeps its one speciality. The slate holds "candidate" and "category".
/// </summary>
public class QuestNode_Root_Journeyman : QuestNode
{
    protected override bool TestRunInt(Slate slate) => slate.Exists("candidate") && slate.Exists("category");

    protected override void RunInt()
    {
        var quest = QuestGen.quest;
        var slate = QuestGen.slate;
        var candidate = slate.Get<Pawn>("candidate");
        var category = slate.Get<GearCategory>("category");
        string goalsMet = QuestGen.GenerateNewSignal("GoalsMet"), mastered = QuestGen.GenerateNewSignal("Mastered");
        quest.AddPart(new QuestPart_CraftingGoals { outSignal = goalsMet, candidate = candidate, category = category });
        quest.AddPart(new QuestPart_GrantMastery { inSignal = goalsMet, outSignal = mastered, candidate = candidate });
        quest.AddPart(new QuestPart_QuestEnd { inSignal = mastered, outcome = QuestEndOutcome.Success, sendLetter = true });
        quest.AddPart(new QuestPart_Successor { candidate = candidate, rule = SuccessorRule.Eligible });
        QuestGen.AddQuestNameRules(new List<Rule> { new Rule_String("questName", "MakersMark_JourneymanQuestName".Translate(category.Label()).Resolve()) });
        QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("questDescription", "MakersMark_JourneymanQuestDescription".Translate(category.Label(), candidate.LabelShort).Resolve()) });
    }
}

[DefOf]
public static class MakersMarkJourneymanDefOf
{
    public static QuestScriptDef MakersMark_Journeyman;
    public static LetterDef MakersMark_JourneymanOffer;
    static MakersMarkJourneymanDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkJourneymanDefOf));
}

/// <summary>The letter that stays in the stack until the player starts a journeyman quest from it.</summary>
public class ChoiceLetter_JourneymanOffer : ChoiceLetter
{
    public override bool CanDismissWithRightClick => false;

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            yield return new DiaOption("MakersMark_JourneymanChoose".Translate()) { action = Open, resolveTree = true };
            yield return Option_Postpone;
        }
    }

    public void Open() => Find.WindowStack.Add(new Dialog_FoundingOffer(MasteryRules.Candidates(), MasteryRules.Categories(), (pawn, category) =>
    {
        JourneymanOffer.Current?.Start(pawn, category);
        Find.LetterStack.RemoveLetter(this);
    }, "MakersMark_JourneymanDialogTitle"));
}

/// <summary>
/// Offers a journeyman quest by letter once the colony has founded its speciality and has fewer than <see cref="MasterCap.Max"/>
/// masters, one at a time. It checks on a timer, so a master's death or a lost recruit below the cap brings a new offer, and a
/// pending offer is withdrawn when the colony fills up.
/// </summary>
public sealed class JourneymanOffer : GameComponent
{
    public JourneymanOffer(Game game) { }

    public static JourneymanOffer Current => Verse.Current.Game?.GetComponent<JourneymanOffer>();

    private static IEnumerable<ChoiceLetter_JourneymanOffer> Letters => Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_JourneymanOffer>();

    public static bool HasOngoingQuest => Find.QuestManager.QuestsListForReading.Any(q => q.root == MakersMarkJourneymanDefOf.MakersMark_Journeyman && q.State == QuestState.Ongoing);

    /// <summary>True when a journeyman quest should be on offer: a speciality exists, there is room, and none is running.</summary>
    public static bool ShouldOffer => ColonyTraditions.Current?.Speciality != null && MasterCap.HasRoom && !HasOngoingQuest;

    /// <summary>Sends the offer letter unless one is already waiting. Withdraws a waiting one when the cap is full.</summary>
    public void Review()
    {
        var waiting = Letters.ToList();
        if (!MasterCap.HasRoom || HasOngoingQuest)
        {
            foreach (var letter in waiting) Find.LetterStack.RemoveLetter(letter);
            return;
        }
        if (!ShouldOffer || waiting.Count > 0) return;
        var offer = (ChoiceLetter_JourneymanOffer)LetterMaker.MakeLetter("MakersMark_JourneymanLetterLabel".Translate(), "MakersMark_JourneymanLetterText".Translate(MasterCap.Count(), MasterCap.Max), MakersMarkJourneymanDefOf.MakersMark_JourneymanOffer);
        Find.LetterStack.ReceiveLetter(offer);
    }

    /// <summary>Starts a journeyman quest for the candidate in the category.</summary>
    public Quest Start(Pawn candidate, GearCategory category)
    {
        var slate = new Slate();
        slate.Set("candidate", candidate);
        slate.Set("category", category);
        return QuestUtility.GenerateQuestAndMakeAvailable(MakersMarkJourneymanDefOf.MakersMark_Journeyman, slate);
    }

    public override void GameComponentTick()
    {
        if (Find.TickManager.TicksGame % 250 != 125) return;
        Review();
    }
}
