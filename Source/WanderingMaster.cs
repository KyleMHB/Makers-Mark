using System;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace MakersMark;

/// <summary>
/// The "wandering master craftsman" joiner: a quest that offers the colony a free roster master of a specialist faction. How
/// often it comes is the incident's baseChance (Defs/WanderingMasterDefs.xml). The master stays on their roster until the
/// colony accepts; a refusal or timeout leaves everything as it was.
/// </summary>
public class IncidentWorker_WanderingMaster : IncidentWorker_GiveQuest
{
    protected override bool CanFireNowSub(IncidentParms parms) => base.CanFireNowSub(parms) && FreeMasters.All().Any();
}

/// <summary>The quest script: a joiner who walks in, like a vanilla wanderer, but a master of a specialist faction.</summary>
public class QuestNode_Root_WanderingMaster : QuestNode_Root_WandererJoin
{
    private const int TimeoutTicks = 60000;

    private string signalAccept, signalReject;

    protected override void RunInt()
    {
        base.RunInt();
        var quest = QuestGen.quest;
        quest.Delay(TimeoutTicks, delegate { QuestGen_End.End(quest, QuestEndOutcome.Fail); });
    }

    protected override bool TestRunInt(Slate slate) => base.TestRunInt(slate) && FreeMasters.All().Any();

    public override Pawn GeneratePawn() => GeneratePawn_NewTemp(null);

    public override Pawn GeneratePawn_NewTemp(Map map) => FreeMasters.All().RandomElementWithFallback();

    protected override void AddSpawnPawnQuestParts(Quest quest, Map map, Pawn pawn)
    {
        signalAccept = QuestGenUtility.HardcodedSignalWithQuestID("Accept");
        signalReject = QuestGenUtility.HardcodedSignalWithQuestID("Reject");
        quest.Signal(signalAccept, delegate
        {
            // SetFaction teaches the colony their tradition and takes them off the roster (Patch_Pawn_SetFaction_*).
            quest.SetFaction(Gen.YieldSingle(pawn), Faction.OfPlayer);
            quest.PawnsArrive(Gen.YieldSingle(pawn), null, map.Parent);
            QuestGen_End.End(quest, QuestEndOutcome.Success);
        });
        quest.Signal(signalReject, delegate
        {
            quest.GiveDiedOrDownedThoughts(pawn, PawnDiedOrDownedThoughtsKind.DeniedJoining);
            QuestGen_End.End(quest, QuestEndOutcome.Fail);
        });
    }

    [Obsolete]
    public override void SendLetter(Quest quest, Pawn pawn) => SendLetter_NewTemp(quest, pawn, Find.AnyPlayerHomeMap);

    public override void SendLetter_NewTemp(Quest quest, Pawn pawn, Map map)
    {
        var entry = MakersMarkWorld.Current?.RosterEntryOf(pawn);
        var tradition = entry?.tradition;
        string faction = pawn.Faction?.Name ?? tradition?.factionName ?? string.Empty;
        TaggedString title = "MakersMark_MasterJoinerLabel".Translate(pawn.LabelShort);
        TaggedString text = tradition == null
            ? "MakersMark_MasterJoinerTextPlain".Translate(pawn.LabelShort, faction)
            : "MakersMark_MasterJoinerText".Translate(pawn.LabelShort, faction, tradition.category.Label(), tradition.Describe());
        QuestNode_Root_WandererJoin_WalkIn.ApplyBestSkillInfoToLetter(ref text, pawn);
        var letter = (ChoiceLetter_AcceptJoiner)LetterMaker.MakeLetter(title, text, LetterDefOf.AcceptJoiner);
        letter.signalAccept = signalAccept;
        letter.signalReject = signalReject;
        letter.quest = quest;
        letter.overrideMap = map;
        letter.StartTimeout(TimeoutTicks);
        Find.LetterStack.ReceiveLetter(letter);
    }
}
