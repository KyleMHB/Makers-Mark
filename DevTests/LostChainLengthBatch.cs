using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// Chain length set in each lost tradition's def. The first fragment lies in an ancient danger and the last is held by a
// settlement; each fragment between lies in its own ancient archive site, found one after another. A tradition of two fragments
// has no site: its first names the holder at once. One of four has two sites. The fragment's label, the study and the holder's
// stock follow the def's count.
public sealed class LostChainLengthBatch : Batch
{
    private const string P = "makersmark.lostchainlength.";
    private const string Xml = P + "each-tradition-sets-its-fragment-count-in-xml", Two = P + "a-two-fragment-chain-reveals-the-holder-with-no-site",
        Four = P + "a-four-fragment-chain-sends-the-colony-to-a-second-site", StudyFour = P + "the-study-needs-every-fragment-of-a-four-fragment-tradition";

    public override string Id => "makersmark-lostchainlength";
    public override int SegmentCount => 1;
    public override int MapSize => 50;

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Xml, Levels.Mechanical, "every lost tradition has at least two fragments in XML, and the XML gives chains of 2, 3 and 4"),
        new PlannedCase(Two, Levels.PlayerWorkflow, "the first fragment of a two-fragment tradition, taken home, starts its quest with no site and reveals the settlement holding fragment 2, whose trader sells it; the label says \"fragment 1 of 2\""),
        new PlannedCase(Four, Levels.PlayerWorkflow, "in a four-fragment chain, taking fragment 2 from the quest's site puts fragment 3 in a new ancient archive site with a letter, and the quest points there; taking fragment 3 reveals the settlement holding fragment 4"),
        new PlannedCase(StudyFour, Levels.Mechanical, "with fragments 1 to 4 of a four-fragment tradition on the home map the study can start, and not with three of them"),
    };

    private static int LettersSince(int count, string label) => Find.LetterStack.LettersListForReading.Skip(count).Count(l => l.Label.ToString() == label);

    private static string QuestText(Quest quest) => string.Join("\n", quest.PartsListForReading.Select(p => p.DescriptionPart).Where(t => !t.NullOrEmpty()));

    private static bool PointsTo(Quest quest, WorldObject target) => quest.PartsListForReading.SelectMany(p => p.QuestLookTargets).Any(t => t.WorldObject == target);

    // Takes the fragment out of its site into the colonist's pack, as carrying it out of the site would.
    private static void TakeFromSite(LostFragment fragment, Pawn colonist)
    {
        foreach (var site in Find.WorldObjects.Sites)
            foreach (var part in site.parts)
                if (part.things != null && part.things.Contains(fragment)) part.things.Remove(fragment);
        colonist.inventory.innerContainer.TryAdd(fragment);
    }

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        LostFragmentCounts.Restore();
        var map = ctx.Map;
        var lost = LostTraditions.Current;
        var chains = LostChains.Current;
        var defs = DefDatabase<LostTraditionDef>.AllDefsListForReading;

        {
            var c = ctx.Begin(Xml);
            c.Observe("counts", string.Join(", ", defs.Select(d => d.defName.Replace("MakersMark_Lost_", "") + " " + d.fragments)));
            c.Step(defs.Count > 0 && defs.All(d => d.fragments >= 2), "every lost tradition has at least two fragments");
            c.Step(new[] { 2, 3, 4 }.All(n => defs.Any(d => d.fragments == n)), "the XML gives chains of 2, 3 and 4");
            c.Conclude();
        }

        if (!Kit.Require(ctx, Two, (lost != null && lost.Drawn.Count >= 2 && chains != null && LostChains.HolderCandidates().Count > 0, "the world drew lost traditions and has settlements")))
            yield break;
        var near = Kit.Area(ctx, 10, 6).CenterCell;
        var colonist = Kit.Worker(ctx, near + new IntVec3(0, 0, -3), WorkTypeDefOf.Research, SkillDefOf.Intellectual);
        colonist.workSettings.SetPriority(WorkTypeDefOf.Research, 0);

        try
        {
            {
                var c = ctx.Begin(Two);
                chains.Clear();
                LostFragmentCounts.SetAll(2);
                var first = chains.DropFirst();
                var def = first?.TraditionDef;
                c.Step(first != null && first.LabelNoCount.Contains("fragment 1 of 2"), "the fragment's label says it is one of two");
                c.Observe("label", first?.LabelNoCount);
                if (first == null) yield break;
                int letters = Find.LetterStack.LettersListForReading.Count, sites = Find.WorldObjects.Sites.Count;
                GenSpawn.Spawn(first, near, map);
                chains.Poll();
                var chain = chains.Of(def);
                var quest = chain?.Quest;
                c.Step(quest != null && quest.State == QuestState.Ongoing, "taking it home starts the quest");
                c.Step(Find.WorldObjects.Sites.Count == sites, "with no ancient archive site");
                c.Step(chain?.step == ChainStep.LastRevealed && chain.holder != null, "the chain is at the last fragment, held by a settlement");
                c.Step(LettersSince(letters, "MakersMark_HolderRevealedLabel".Translate(def.LabelCap).ToString()) == 1, "a letter names the holder");
                var stocked = chain?.holder?.trader.StockListForReading.OfType<LostFragment>().Where(f => f.TraditionDefName == def.defName).ToList();
                c.Step(stocked != null && stocked.Count == 1 && stocked[0].Number == 2, "the holder's trader sells fragment 2");
                var text = quest == null ? "" : QuestText(quest);
                c.Observe("quest", text).Observe("description", quest?.description.ToString());
                c.Step(quest != null && chain.holder != null && text.Contains(chain.holder.LabelCap) && PointsTo(quest, chain.holder), "the quest says who holds it and points there");
                c.Step(quest != null && !quest.description.ToString().Contains("ancient archive"), "the quest's description sends the colony to no archive");
                first.Destroy();
                // The next case may draw the same tradition and holder: take its fragment out of the stock.
                if (stocked != null) foreach (var f in stocked) f.Destroy();
                c.Conclude();
            }

            {
                var c = ctx.Begin(Four);
                chains.Clear();
                LostFragmentCounts.SetAll(4);
                var first = chains.DropFirst();
                var def = first?.TraditionDef;
                if (!Kit.Require(ctx, Four, (first != null, "a first fragment dropped"))) yield break;
                GenSpawn.Spawn(first, near, map);
                chains.Poll();
                var chain = chains.Of(def);
                var quest = chain?.Quest;
                var firstSite = chain?.place as Site;
                c.Step(quest != null && chain.step == ChainStep.Found && chain.waiting?.Number == 2 && firstSite != null, "the quest's site holds fragment 2");
                if (quest == null || firstSite == null) yield break;

                int letters = Find.LetterStack.LettersListForReading.Count;
                TakeFromSite(chain.waiting, colonist);
                chains.Poll();
                var secondSite = chain.place as Site;
                c.Step(chain.step == ChainStep.Found && chain.next == 3, "the chain is after fragment 3");
                c.Step(secondSite != null && secondSite != firstSite && secondSite.Spawned
                    && secondSite.parts.Any(p => p.things != null && p.things.OfType<LostFragment>().Any(f => f.TraditionDefName == def.defName && f.Number == 3)),
                    "fragment 3 lies in a new ancient archive site");
                c.Step(LettersSince(letters, "MakersMark_NextFragmentLabel".Translate(def.LabelCap).ToString()) == 1, "a letter says where");
                var text = QuestText(quest);
                c.Observe("quest", text);
                c.Step(secondSite != null && text.Contains("MakersMark_QuestFragmentAt".Translate(3, secondSite.LabelCap).ToString()) && PointsTo(quest, secondSite), "the quest says so and points there");
                c.Step(chain.holder == null, "no settlement holds anything yet");

                letters = Find.LetterStack.LettersListForReading.Count;
                if (chain.waiting != null) TakeFromSite(chain.waiting, colonist);
                chains.Poll();
                c.Step(chain.step == ChainStep.LastRevealed && chain.holder != null, "taking fragment 3 reveals the holder");
                c.Step(LettersSince(letters, "MakersMark_HolderRevealedLabel".Translate(def.LabelCap).ToString()) == 1, "a letter names it");
                var stocked = chain.holder?.trader.StockListForReading.OfType<LostFragment>().Where(f => f.TraditionDefName == def.defName).ToList();
                c.Observe("holder stock", stocked == null ? "none" : string.Join(", ", stocked.Select(f => f.LabelNoCount)));
                c.Step(stocked != null && stocked.Count == 1 && stocked[0].Number == 4, "the holder's trader sells fragment 4");
                text = QuestText(quest);
                c.Observe("quest after", text);
                c.Step(chain.holder != null && text.Contains("fragment 4"), "the quest names fragment 4");
                foreach (var t in colonist.inventory.innerContainer.OfType<LostFragment>().ToList()) t.Destroy();
                if (!first.Destroyed) first.Destroy();
                c.Conclude();
            }

            {
                var c = ctx.Begin(StudyFour);
                LostFragmentCounts.SetAll(4);
                var tradition = lost.Drawn[0];
                var def = tradition.Lost;
                var parts = new List<Thing>();
                for (int n = 1; n <= 4; n++)
                    parts.Add(GenSpawn.Spawn(LostFragments.Make(def, n), near + new IntVec3(n, 0, 2), map));
                c.Step(!ColonyTraditions.Current.Knows(tradition) && LostStudies.CanStudy(map, tradition), "with all four on the home map the study can start");
                parts[3].Destroy();
                c.Step(!LostStudies.CanStudy(map, tradition), "and not with three");
                foreach (var t in parts) if (!t.Destroyed) t.Destroy();
                c.Conclude();
            }
        }
        finally
        {
            chains.Clear();
            LostFragmentCounts.Restore();
        }
    }
}
