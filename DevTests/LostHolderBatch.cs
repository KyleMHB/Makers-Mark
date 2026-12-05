using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RimWorldDevTests;
using Verse;

namespace MakersMark.DevTests;

// The settlement holding a lost tradition's third fragment (ticket 06), and a fragment never being lost before the colony takes
// it. Taking the second fragment reveals a non-player settlement; its trader sells the third at the XML price and its map, made
// whenever the colony attacks, has it inside; there is only ever one copy. If the holder goes, the fragment stays in its ruins,
// goes to another base of the same faction, or turns up in a new ancient archive site. A second fragment lost with its site's map
// turns up in a new site the same way.
public sealed class LostHolderBatch : Batch
{
    private const string P = "makersmark.lostholder.";
    private const string Canary = P + "canary", SecondLost = P + "a-second-fragment-lost-with-its-sites-map-moves-to-a-new-site",
        Reveal = P + "taking-the-second-fragment-reveals-the-holder", Stock = P + "the-holders-trader-sells-the-one-third-fragment-at-the-xml-price",
        Attack = P + "attacking-the-holder-finds-the-fragment-inside-and-looting-it-ends-both-routes", Buy = P + "buying-it-from-the-holder-ends-both-routes",
        OtherBase = P + "a-destroyed-holder-passes-the-fragment-to-another-base-of-its-faction", Defeated = P + "with-the-faction-defeated-the-fragment-moves-to-a-new-site",
        Ruins = P + "a-holder-defeated-by-the-colony-leaves-the-fragment-in-its-ruins", Study = P + "with-all-three-fragments-the-study-can-start",
        Reload = P + "reload-keeps-the-holder-and-a-moved-fragment";

    public override string Id => "makersmark-lostholder";
    public override int SegmentCount => 2;
    public override int MapSize => 50;

    private static readonly IntVec3 SettlementMapSize = new IntVec3(100, 1, 100);

    public override IReadOnlyList<PlannedCase> Plan => new[]
    {
        new PlannedCase(Canary, Levels.Mechanical, "the holder's numbers are in XML, every trader kind has the fragment stock generator, and the world has settlements that may hold it"),
        new PlannedCase(SecondLost, Levels.PlayerWorkflow, "the second fragment left on its site's map when the map is removed turns up in a new ancient archive, with a letter, and the quest goes on"),
        new PlannedCase(Reveal, Levels.PlayerWorkflow, "a colonist taking the second fragment reveals a non-player settlement holding the third: a letter names it, the quest says so and points to it"),
        new PlannedCase(Stock, Levels.PlayerWorkflow, "the holder's trader stock has the third fragment once, at the XML price; another settlement's has none; a restock makes it again, still once"),
        new PlannedCase(Attack, Levels.PlayerWorkflow, "the holder's map has the fragment inside, taken out of the stock; a map made again after leaving has it again; a colonist looting it ends the chain step, and no map or stock makes another"),
        new PlannedCase(Buy, Levels.PlayerWorkflow, "buying the fragment from the holder's trader into a caravan ends the chain step, and no restock makes another"),
        new PlannedCase(OtherBase, Levels.PlayerWorkflow, "the holder destroyed while its faction has other bases: the nearest becomes the holder and a letter names it"),
        new PlannedCase(Defeated, Levels.PlayerWorkflow, "the holder's faction defeated: the fragment turns up in a new ancient archive site with a letter; that site destroyed, it turns up in another, never two copies"),
        new PlannedCase(Ruins, Levels.PlayerWorkflow, "the colony defeating the holder with the fragment lying inside: it stays in the ruins and no site is made; once the ruins' map is gone it moves to a new site"),
        new PlannedCase(Study, Levels.Mechanical, "with fragments 1, 2 and 3 of a tradition on the home map, the study can start"),
        new PlannedCase(Reload, Levels.Mechanical, "after save and load a chain's holder and another chain's fragment moved to a site are as before, and a poll moves nothing"),
    };

    private static List<LostChain> ChainList(LostChains chains) => (List<LostChain>)AccessTools.Field(typeof(LostChains), "chains").GetValue(chains);

    // Every live copy of the tradition's numbered fragment: on maps and in caravans, in settlement stocks and in site parts.
    private static List<LostFragment> Copies(LostTraditionDef def, int number)
    {
        var found = new List<LostFragment>(LostFragments.Of(def));
        foreach (var s in Find.WorldObjects.Settlements)
            if (s.trader?.GetDirectlyHeldThings() is ThingOwner stock) found.AddRange(stock.OfType<LostFragment>());
        foreach (var site in Find.WorldObjects.Sites)
            foreach (var part in site.parts)
                if (part.things != null) found.AddRange(part.things.OfType<LostFragment>());
        return found.Where(f => !f.Destroyed && f.TraditionDefName == def.defName && f.Number == number).Distinct().ToList();
    }

    private static int LettersSince(int count, string label) => Find.LetterStack.LettersListForReading.Skip(count).Count(l => l.Label.ToString() == label);

    private static string QuestText(Quest quest) => string.Join("\n", quest.PartsListForReading.Select(p => p.DescriptionPart).Where(t => !t.NullOrEmpty()));

    private static bool PointsTo(Quest quest, WorldObject target) => quest.PartsListForReading.SelectMany(p => p.QuestLookTargets).Any(t => t.WorldObject == target);

    private static Map SettlementMap(Settlement settlement) => GetOrGenerateMapUtility.GetOrGenerateMap(settlement.Tile, SettlementMapSize, null);

    // A chain at the third fragment's step, held by the settlement, as the reveal leaves it (with the holder's stock not yet made).
    private static LostChain HeldBy(LostChains chains, LostTraditionDef def, Settlement holder, Quest quest = null)
    {
        ChainList(chains).RemoveAll(x => x.traditionDefName == def.defName);
        var chain = new LostChain { traditionDefName = def.defName, step = ChainStep.LastRevealed, holder = holder, questId = quest?.id ?? -1 };
        ChainList(chains).Add(chain);
        return chain;
    }

    public override IEnumerable<Wait> Segment(int index, BatchContext ctx)
    {
        yield return Wait.Ticks(2);
        // These cases follow a three-fragment chain, whatever the XML gives each tradition; chain lengths have their own batch.
        LostFragmentCounts.SetAll(3);
        var map = ctx.Map;
        var lost = LostTraditions.Current;
        var chains = LostChains.Current;
        var settings = LostChains.Settings;

        if (index == 1)
        {
            var c = ctx.Begin(Reload);
            if (!Kit.Require(ctx, Reload, (chains != null, "the chains are on the loaded world"))) yield break;
            var heldDef = DefDatabase<LostTraditionDef>.GetNamed(ctx.Recall("heldDef"));
            var movedDef = DefDatabase<LostTraditionDef>.GetNamed(ctx.Recall("movedDef"));
            var held = chains.Of(heldDef);
            c.Step(held != null && held.step == ChainStep.LastRevealed && held.holder != null && held.holder.ID.ToString() == ctx.Recall("holder") && held.holder.Spawned, "the holder is the same settlement");
            var moved = chains.Of(movedDef);
            c.Step(moved != null && moved.waiting != null && moved.waiting.thingIDNumber.ToString() == ctx.Recall("moved"), "the moved fragment is the same one");
            c.Step(moved?.place is Site site && site.ID.ToString() == ctx.Recall("site") && site.Spawned
                && site.parts.Any(p => p.things != null && p.things.Contains(moved.waiting)), "it is still in its site");
            int letters = Find.LetterStack.LettersListForReading.Count, sites = Find.WorldObjects.Sites.Count;
            chains.Poll();
            c.Step(Find.LetterStack.LettersListForReading.Count == letters && Find.WorldObjects.Sites.Count == sites && chains.Of(heldDef)?.holder != null, "a poll after the load moves nothing");
            chains.Clear();
            c.Conclude();
            yield break;
        }

        var area = Kit.Area(ctx, 14, 9);
        var near = area.CenterCell;
        {
            var c = ctx.Begin(Canary);
            c.Step(settings.lastFragmentPrice > 0f && settings.holderMaxDistance > 0f && settings.holderHostileWeight > 0f, "the holder's numbers are in XML");
            c.Observe("price", settings.lastFragmentPrice).Observe("maxDistance", settings.holderMaxDistance).Observe("hostileWeight", settings.holderHostileWeight);
            c.Step(DefDatabase<TraderKindDef>.AllDefs.Where(t => t.stockGenerators.Count > 0).All(t => t.stockGenerators.Any(g => g is StockGenerator_LostFragment)), "every trader kind has the fragment stock generator");
            var candidates = LostChains.HolderCandidates();
            c.Observe("candidates", candidates.Count);
            c.Step(candidates.Count >= 3, "the world has settlements that may hold it");
            c.Step(candidates.All(s => !s.Faction.def.permanentEnemy && s.trader.TraderKind != null), "each of a faction the colony could trade with at peace");
            c.Step(lost != null && lost.Drawn.Count >= 2 && chains != null, "the world drew lost traditions");
            if (lost == null || chains == null || candidates.Count < 3) yield break;
            c.Conclude();
        }

        chains.Clear();
        var colonist = Kit.Worker(ctx, near + new IntVec3(0, 0, -3), WorkTypeDefOf.Research, SkillDefOf.Intellectual);
        colonist.workSettings.SetPriority(WorkTypeDefOf.Research, 0);

        // The chain from its start: a first fragment found on the home map starts the quest with its site.
        var first = chains.DropFirst();
        var def = first?.TraditionDef;
        if (!Kit.Require(ctx, SecondLost, (def != null, "a first fragment dropped"))) yield break;
        GenSpawn.Spawn(first, near, map);
        chains.Poll();
        var chain = chains.Of(def);
        var quest = chain?.Quest;
        if (!Kit.Require(ctx, SecondLost, (quest != null && chain.waiting is LostFragment && chain.place is Site, "the quest started and its site's second fragment is tracked"))) yield break;
        var movedLabel = "MakersMark_FragmentMovedLabel".Translate(def.LabelCap).ToString();

        {
            var c = ctx.Begin(SecondLost);
            var oldSite = (Site)chain.place;
            var siteMap = GetOrGenerateMapUtility.GetOrGenerateMap(oldSite.Tile, new IntVec3(50, 1, 50), null);
            var second = chain.waiting;
            c.Step(siteMap != null && second.MapHeld == siteMap, "(setup) the second fragment lies on the site's map");
            int letters = Find.LetterStack.LettersListForReading.Count;
            Current.Game.DeinitAndRemoveMap(siteMap, false);
            c.Step(second.Destroyed, "leaving without it loses it with the map");
            chains.Poll();
            var moved = chain.waiting;
            c.Step(moved != null && moved != second && !moved.Destroyed && moved.Number == 2, "a new second fragment is tracked");
            c.Step(chain.place is Site site && site != oldSite && site.Spawned && site.parts.Any(p => p.things != null && p.things.Contains(moved)), "it lies in a new ancient archive site");
            c.Step(LettersSince(letters, movedLabel) == 1, "a letter says it moved");
            c.Step(Copies(def, 2).Count == 1, "only one second fragment exists");
            c.Step(quest.State == QuestState.Ongoing && chain.step == ChainStep.Found, "the quest goes on, still after the second fragment");
            c.Step(quest.PartsListForReading.SelectMany(p => p.QuestLookTargets).Any(t => t.WorldObject == chain.place), "the quest points to the new site");
            c.Conclude();
        }

        Settlement holder;
        {
            var c = ctx.Begin(Reveal);
            var site = (Site)chain.place;
            var second = chain.waiting;
            site.parts.First(p => p.things != null && p.things.Contains(second)).things.Remove(second);
            colonist.inventory.innerContainer.TryAdd(second);
            int letters = Find.LetterStack.LettersListForReading.Count;
            chains.Poll();
            holder = chain.holder;
            c.Step(chain.step == ChainStep.LastRevealed, "the chain is at the third fragment");
            c.Step(holder != null && LostChains.FitHolder(holder) && holder.Faction != Faction.OfPlayer, "a non-player settlement holds it");
            c.Observe("holder", holder?.LabelCap + " of " + holder?.Faction?.Name + (holder?.Faction?.HostileTo(Faction.OfPlayer) == true ? " (hostile)" : ""));
            var label = "MakersMark_HolderRevealedLabel".Translate(def.LabelCap).ToString();
            var letter = Find.LetterStack.LettersListForReading.Skip(letters).FirstOrDefault(l => l.Label.ToString() == label);
            c.Step(letter is ChoiceLetter cl && holder != null && cl.Text.ToString().Contains(holder.LabelCap), "a letter names the settlement");
            var text = string.Join("\n", quest.PartsListForReading.Select(p => p.DescriptionPart).Where(t => !t.NullOrEmpty()));
            c.Observe("quest", text);
            c.Step(holder != null && text.Contains(holder.LabelCap), "the quest says who holds it");
            c.Step(quest.PartsListForReading.SelectMany(p => p.QuestLookTargets).Any(t => t.WorldObject == holder), "and points to the settlement");
            colonist.inventory.innerContainer.Remove(second);
            second.Destroy();
            if (holder == null) yield break;
            c.Conclude();
        }

        {
            var c = ctx.Begin(Stock);
            var stock = holder.trader.StockListForReading;
            var inStock = stock.OfType<LostFragment>().Where(f => f.TraditionDefName == def.defName && f.Number == 3).ToList();
            c.Step(inStock.Count == 1, "the holder's trader sells the third fragment");
            var other = LostChains.HolderCandidates().FirstOrDefault(s => s != holder);
            c.Step(other != null && !other.trader.StockListForReading.OfType<LostFragment>().Any(), "another settlement's trader does not");
            var price = inStock.Count == 0 ? -1f : TradeUtility.GetPricePlayerBuy(inStock[0], 1.4f, 1f, 0.1f, 0.02f);
            c.Observe("price", price);
            c.Step(price == settings.lastFragmentPrice, "at the price in XML, whatever the trader's factors");
            holder.trader.TryDestroyStock();
            var restocked = holder.trader.StockListForReading.OfType<LostFragment>().ToList();
            c.Step(inStock.All(f => f.Destroyed) && restocked.Count == 1, "a restock makes it again");
            c.Step(Copies(def, 3).Count == 1, "only one third fragment exists");
            c.Conclude();
        }

        {
            var c = ctx.Begin(Attack);
            var holderMap = SettlementMap(holder);
            var inside = holderMap == null ? null : LostFragments.Of(def).FirstOrDefault(f => f.Number == 3 && f.MapHeld == holderMap);
            c.Step(inside != null && inside.Spawned, "the holder's map has the fragment inside");
            c.Step(!holder.trader.GetDirectlyHeldThings().OfType<LostFragment>().Any() && Copies(def, 3).Count == 1, "taken out of the stock: one copy");
            c.Step(inside != null && !LostChains.IsWithColony(inside), "and it is not the colony's while it lies there");
            if (holderMap != null) Current.Game.DeinitAndRemoveMap(holderMap, false);
            chains.Poll();
            c.Step(chain.holder == holder && chain.step == ChainStep.LastRevealed, "leaving the map without it keeps the holder");
            holderMap = SettlementMap(holder);
            inside = holderMap == null ? null : LostFragments.Of(def).FirstOrDefault(f => f.Number == 3 && f.MapHeld == holderMap);
            c.Step(inside != null && Copies(def, 3).Count == 1, "the map made again has it again, still one copy");
            int letters = Find.LetterStack.LettersListForReading.Count;
            if (inside != null)
            {
                inside.DeSpawn();
                colonist.inventory.innerContainer.TryAdd(inside);
            }
            chains.Poll();
            c.Step(chain.step == ChainStep.AllFound && chain.holder == null, "a colonist looting it ends the step");
            c.Step(LettersSince(letters, "MakersMark_AllFragmentsLabel".Translate(def.LabelCap).ToString()) == 1, "a letter says all three are found");
            if (holderMap != null) Current.Game.DeinitAndRemoveMap(holderMap, false);
            holderMap = SettlementMap(holder);
            c.Step(holderMap != null && !LostFragments.Of(def).Any(f => f.Number == 3 && f.MapHeld == holderMap), "the holder's map made again has none");
            if (holderMap != null) Current.Game.DeinitAndRemoveMap(holderMap, false);
            holder.trader.TryDestroyStock();
            c.Step(!holder.trader.StockListForReading.OfType<LostFragment>().Any(), "and a restock makes none");
            var text = string.Join("\n", quest.PartsListForReading.Select(p => p.DescriptionPart).Where(t => !t.NullOrEmpty()));
            c.Step(text.Contains("MakersMark_QuestStudyFragments".Translate()), "the quest now asks for the study");
            colonist.inventory.innerContainer.Remove(inside);
            inside?.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Buy);
            ChainList(chains).RemoveAll(x => x.traditionDefName == def.defName);
            ChainList(chains).Add(new LostChain { traditionDefName = def.defName, step = ChainStep.Found });
            chains.NoteFound(def, 2);
            var buyChain = chains.Of(def);
            var seller = buyChain.holder;
            var fragment = seller?.trader.StockListForReading.OfType<LostFragment>().FirstOrDefault(f => f.Number == 3);
            c.Step(fragment != null, "(setup) the holder's trader has it");
            c.Step(seller != null && !seller.Faction.def.permanentEnemy, "the holder's faction is one that trades");
            var buyer = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true));
            var caravan = seller == null ? null : CaravanMaker.MakeCaravan(new[] { buyer }, Faction.OfPlayer, seller.Tile, true);
            if (fragment != null && caravan != null)
            {
                seller.trader.GiveSoldThingToPlayer(fragment, 1, buyer);
                c.Step(caravan.AllThings.Contains(fragment), "the bought fragment travels with the caravan");
            }
            chains.Poll();
            c.Step(buyChain.step == ChainStep.AllFound, "buying it ends the step");
            seller?.trader.TryDestroyStock();
            c.Step(seller != null && !seller.trader.StockListForReading.OfType<LostFragment>().Any(), "a restock makes no other");
            c.Step(Copies(def, 3).Count == 1, "only the bought copy exists");
            caravan?.Destroy();
            if (!buyer.Destroyed) buyer.Destroy();
            if (fragment != null && !fragment.Destroyed) fragment.Destroy();
            c.Conclude();
        }

        // A faction with at least two settlements that may hold it.
        var twoBases = LostChains.HolderCandidates().GroupBy(s => s.Faction).FirstOrDefault(g => g.Count() >= 2);
        {
            var c = ctx.Begin(OtherBase);
            if (!Kit.Require(ctx, OtherBase, (twoBases != null, "a faction has two settlements"))) yield break;
            var doomed = twoBases.First();
            var otherChain = HeldBy(chains, def, doomed, quest);
            var expected = twoBases.Where(s => s != doomed).OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(doomed.Tile, s.Tile)).First();
            int letters = Find.LetterStack.LettersListForReading.Count;
            doomed.Destroy();
            chains.Poll();
            c.Step(otherChain.holder == expected && otherChain.step == ChainStep.LastRevealed, "the nearest other base of the faction holds it");
            var letter = Find.LetterStack.LettersListForReading.Skip(letters).FirstOrDefault(l => l.Label.ToString() == movedLabel);
            c.Step(letter is ChoiceLetter cl && cl.Text.ToString().Contains(expected.LabelCap), "a letter names it");
            c.Step(expected.trader.StockListForReading.OfType<LostFragment>().Count() == 1 && Copies(def, 3).Count == 1, "its trader sells the one copy");
            c.Step(QuestText(quest).Contains(expected.LabelCap) && PointsTo(quest, expected), "the quest names the new holder and points to it");
            c.Conclude();
        }

        Site movedSite = null;
        {
            var c = ctx.Begin(Defeated);
            var otherChain = chains.Of(def);
            var faction = otherChain.holder?.Faction;
            if (!Kit.Require(ctx, Defeated, (faction != null, "the chain has a holder"))) yield break;
            bool wasDefeated = faction.defeated;
            try
            {
                int letters = Find.LetterStack.LettersListForReading.Count;
                faction.defeated = true;
                chains.Poll();
                var site = otherChain.place as Site;
                c.Step(otherChain.holder == null && site != null && site.Spawned && site.parts.Any(p => p.things != null && p.things.Contains(otherChain.waiting)), "the fragment lies in a new ancient archive site");
                c.Step(LettersSince(letters, movedLabel) == 1, "a letter says it moved");
                c.Step(Copies(def, 3).Count == 1, "one copy: the holder's stock copy is gone");
                c.Step(site != null && QuestText(quest).Contains(site.LabelCap) && PointsTo(quest, site), "the quest says where it went and points to the site");
                site?.Destroy();
                chains.Poll();
                movedSite = otherChain.place as Site;
                c.Step(movedSite != null && movedSite != site && movedSite.Spawned && Copies(def, 3).Count == 1, "that site destroyed, it turns up in another, still one copy");
                // The colony goes there: the site's map has the fragment lying on it.
                var siteMap = movedSite == null ? null : GetOrGenerateMapUtility.GetOrGenerateMap(movedSite.Tile, new IntVec3(50, 1, 50), null);
                var onSite = siteMap == null ? null : LostFragments.Of(def).FirstOrDefault(f => f.Number == 3 && f.MapHeld == siteMap);
                c.Step(onSite != null && onSite.Spawned && !LostChains.IsWithColony(onSite) && otherChain.waiting == onSite, "the moved site's map has it lying there, not yet the colony's");
                if (siteMap != null) Current.Game.DeinitAndRemoveMap(siteMap, false);
                chains.Poll();
                c.Step(otherChain.place is Site again && again.Spawned && Copies(def, 3).Count == 1, "left there, it moves on again");
            }
            finally
            {
                faction.defeated = wasDefeated;
            }
            c.Conclude();
        }

        // The other drawn tradition, for the ruins.
        var ruinsDef = lost.Drawn.Select(t => t.Lost).First(d => d != def);
        {
            var c = ctx.Begin(Ruins);
            var target = LostChains.HolderCandidates().FirstOrDefault(s => s.Faction.HostileTo(Faction.OfPlayer) && LostChains.HolderCandidates(s.Faction).Count >= 2)
                ?? LostChains.HolderCandidates().First();
            var ruinsChain = HeldBy(chains, ruinsDef, target);
            var holderMap = SettlementMap(target);
            var inside = holderMap == null ? null : LostFragments.Of(ruinsDef).FirstOrDefault(f => f.Number == 3 && f.MapHeld == holderMap);
            if (!Kit.Require(ctx, Ruins, (inside != null, "the holder's map has the fragment"))) yield break;
            foreach (var pawn in holderMap.mapPawns.AllPawnsSpawned.Where(p => p.Faction == target.Faction).ToList()) pawn.Kill(null);
            var raider = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer, forceGenerateNewPawn: true));
            GenSpawn.Spawn(raider, CellFinder.RandomClosewalkCellNear(holderMap.Center, holderMap, 10), holderMap);
            int sites = Find.WorldObjects.Sites.Count;
            SettlementDefeatUtility.CheckDefeated(target);
            c.Step(target.Destroyed && holderMap.Parent is DestroyedSettlement, "(setup) the colony defeated the settlement");
            chains.Poll();
            c.Step(ruinsChain.holder == null && ruinsChain.waiting == inside && ruinsChain.place == holderMap.Parent, "the fragment stays in the ruins");
            c.Step(Find.WorldObjects.Sites.Count == sites && Copies(ruinsDef, 3).Count == 1, "no site is made and there is one copy");
            Current.Game.DeinitAndRemoveMap(holderMap, false);
            chains.Poll();
            c.Step(ruinsChain.place is Site site && site.Spawned && site.parts.Any(p => p.things != null && p.things.Contains(ruinsChain.waiting)) && Copies(ruinsDef, 3).Count == 1,
                "once the ruins' map is gone without it, it turns up in a new site");
            if (raider.Spawned) raider.Destroy();
            c.Conclude();
        }

        {
            var c = ctx.Begin(Study);
            var tradition = lost.Drawn.First(t => t.Lost == def);
            var parts = new List<Thing>();
            for (int n = 1; n <= def.fragments; n++)
                parts.Add(GenSpawn.Spawn(LostFragments.Make(def, n), near + new IntVec3(n, 0, 2), map));
            c.Step(LostStudies.CanStudy(map, tradition) && LostStudies.NextToStudy(map) == tradition, "with all three on the home map the study can start");
            parts[2].Destroy();
            c.Step(!LostStudies.CanStudy(map, tradition), "and not without the third");
            foreach (var t in parts) if (!t.Destroyed) t.Destroy();
            c.Conclude();
        }

        // Saved: the first tradition's chain with a fragment moved to a site, and the second's with a holder.
        {
            var held = LostChains.HolderCandidates().First();
            var heldChain = HeldBy(chains, ruinsDef, held);
            var moved = chains.Of(def);
            ctx.Remember("heldDef", ruinsDef.defName);
            ctx.Remember("holder", held.ID.ToString());
            ctx.Remember("movedDef", def.defName);
            ctx.Remember("moved", moved?.waiting?.thingIDNumber.ToString() ?? "none");
            ctx.Remember("site", moved?.place?.ID.ToString() ?? "none");
        }
        yield return Wait.Reload();
    }
}
