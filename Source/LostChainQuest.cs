using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace MakersMark;

/// <summary>
/// The first node of the lost chain quest (1.7/Defs/LostTraditions/LostChainDefs.xml). The rest are vanilla's site nodes. The
/// slate holds "lostTradition". Names the tradition and its number of fragments in the quest's text, and adds the line that says
/// where the fragment the colony is after lies. When the tradition has a fragment between the first and the last, it sets
/// "lostSiteNeeded" so the quest makes the second fragment's site, and adds the watch for it (its signal is kept in the slate
/// as "secondFragmentFoundSignal"). With two fragments the chain reveals the holder of the last at once (<see cref="LostChains.MarkFound"/>).
/// </summary>
public class QuestNode_LostChainSetup : QuestNode
{
    protected override bool TestRunInt(Slate slate) => slate.Exists("lostTradition");

    protected override void RunInt()
    {
        var quest = QuestGen.quest;
        var slate = QuestGen.slate;
        var def = slate.Get<LostTraditionDef>("lostTradition");
        bool site = def.fragments > 2;
        slate.Set("lostSiteNeeded", site);
        if (site)
        {
            string found = QuestGen.GenerateNewSignal("SecondFragmentFound");
            quest.AddPart(new QuestPart_LostFragmentWatch { traditionDefName = def.defName, number = 2, outSignal = found });
            slate.Set("secondFragmentFoundSignal", found);
        }
        quest.AddPart(new QuestPart_LostHolder { traditionDefName = def.defName });
        QuestGen.AddQuestNameRules(new List<Rule> { new Rule_String("traditionLabel", def.LabelCap) });
        QuestGen.AddQuestDescriptionRules(new List<Rule>
        {
            new Rule_String("traditionLabel", def.LabelCap), new Rule_String("traditionLore", def.LoreLine()),
            new Rule_String("fragmentCount", def.fragments.ToString()),
        });
        QuestGen.AddQuestDescriptionConstants(new Dictionary<string, string> { { "lostNext", site ? "site" : "holder" } });
    }
}

/// <summary>
/// Waits for the colony to get a numbered fragment of a tradition. Checked on the chain's poll (<see cref="LostChains.Poll"/>).
/// Once it has, sends <see cref="outSignal"/> once and records it on the chain. The quest does not end on it: the nodes that
/// continue the chain listen for the signal.
/// </summary>
public class QuestPart_LostFragmentWatch : QuestPart
{
    public string traditionDefName;
    public int number;
    public string outSignal;
    private bool fired;

    public bool Fired => fired;
    public LostTraditionDef TraditionDef => traditionDefName == null ? null : DefDatabase<LostTraditionDef>.GetNamedSilentFail(traditionDefName);

    public override string DescriptionPart => fired ? null : "MakersMark_QuestFindFragment".Translate(number).Resolve();

    public void Check()
    {
        if (fired || TraditionDef == null) return;
        if (!LostFragments.Of(TraditionDef).Any(f => f.Number == number && LostChains.IsWithColony(f))) return;
        fired = true;
        LostChains.Current?.NoteFound(TraditionDef, number);
        if (!outSignal.NullOrEmpty()) Find.SignalManager.SendSignal(new Signal(outSignal));
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref traditionDefName, "traditionDefName");
        Scribe_Values.Look(ref number, "number");
        Scribe_Values.Look(ref outSignal, "outSignal");
        Scribe_Values.Look(ref fired, "fired");
    }
}

/// <summary>
/// The ancient site's stash. Places the second fragment of the quest's tradition (the slate's "lostTradition") in the site, and
/// maybe relic parts, in place of the item stash worker's items made from defs, which cannot say which tradition's fragment it
/// is. The site's map is made by the stash gen step (GenStepDef of the same name as the part).
/// </summary>
public class SitePartWorker_LostFragmentStash : SitePartWorker
{
    public override void Notify_GeneratedByQuestGen(SitePart part, Slate slate, List<Rule> outExtraDescriptionRules, Dictionary<string, string> outExtraDescriptionConstants)
    {
        base.Notify_GeneratedByQuestGen(part, slate, outExtraDescriptionRules, outExtraDescriptionConstants);
        var def = slate.Get<LostTraditionDef>("lostTradition");
        var things = new List<Thing>();
        if (def != null) things.Add(LostFragments.Make(def, 2));
        var parts = LostChains.RollSiteRelicParts();
        if (parts != null) things.Add(parts);
        part.things = new ThingOwner<Thing>(part, oneStackOnly: false);
        part.things.dontTickContents = true;
        part.things.TryAddRangeOrTransfer(things, canMergeWithExistingStacks: false);
    }
}
