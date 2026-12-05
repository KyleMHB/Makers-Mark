using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// The last fragment and the settlement holding it, and keeping a fragment from being lost before the colony takes it.
///
/// A settlement's trader stock is destroyed at every restock and its map is made anew at every attack, so the last fragment is
/// not put there once: the holder's stock generator and its map generation each make it when no copy is in the world
/// (<see cref="LostChain.waiting"/> holds the one copy). If the holder goes (destroyed, its faction defeated, or taken by the
/// player through a mod), the fragment stays in its ruins when it lies on the ruins' map, else goes to another settlement of
/// the same faction, else to a new ancient archive site. Any later fragment lost from where it lay (its map removed or
/// its site destroyed) turns up in a new site too. Each move sends a letter and the quest points to the new place.
/// </summary>
public sealed partial class LostChains
{
    private static bool Alive(Thing thing) => thing != null && !thing.Destroyed;

    private static PlanetTile HomeTile() => Find.AnyPlayerHomeMap?.Tile ?? PlanetTile.Invalid;

    /// <summary>
    /// True when the settlement may hold a fragment: spawned, of a living non-player faction the player can see, and one the
    /// player could trade with once at peace. A permanent enemy (pirates) never trades, so its holder could only be raided.
    /// </summary>
    public static bool FitHolder(Settlement settlement) =>
        settlement != null && settlement.Spawned && !settlement.Destroyed && settlement.trader?.TraderKind != null
        && settlement.Faction is Faction faction && !faction.IsPlayer && !faction.Hidden && !faction.defeated && !faction.temporary && !faction.def.permanentEnemy;

    /// <summary>The settlements that may hold a fragment, on the colony's own layer of the world, of one faction when given.</summary>
    public static List<Settlement> HolderCandidates(Faction of = null)
    {
        var home = HomeTile();
        return Find.WorldObjects.Settlements.Where(s => FitHolder(s) && (of == null || s.Faction == of) && (!home.Valid || s.Tile.Layer == home.Layer)).ToList();
    }

    /// <summary>
    /// A settlement to hold the last fragment: any within the XML distance of the colony, likelier a hostile one; the nearest few
    /// when none is that near. Null when there is none.
    /// </summary>
    public static Settlement ChooseHolder()
    {
        var all = HolderCandidates();
        if (all.Count == 0) return null;
        var home = HomeTile();
        var settings = Settings;
        var pool = all;
        if (home.Valid)
        {
            float Distance(Settlement s) => Find.WorldGrid.ApproxDistanceInTiles(home, s.Tile);
            pool = all.Where(s => Distance(s) <= settings.holderMaxDistance).ToList();
            if (pool.Count == 0) pool = all.OrderBy(Distance).Take(5).ToList();
        }
        return pool.RandomElementByWeight(s => s.Faction.HostileTo(Faction.OfPlayer) ? System.Math.Max(0.001f, settings.holderHostileWeight) : 1f);
    }

    /// <summary>True when the settlement can no longer hold the fragment.</summary>
    public static bool HolderLost(Settlement settlement) =>
        settlement == null || settlement.Destroyed || !settlement.Spawned || settlement.Faction == null || settlement.Faction.IsPlayer || settlement.Faction.defeated;

    /// <summary>The silver the holder's trader asks for the last fragment, as the player reads it.</summary>
    public static string Price => Settings.lastFragmentPrice.ToStringMoney();

    /// <summary>Picks the holder of the chain's last fragment and tells the player. With no settlement to pick, the fragment goes to a site.</summary>
    private void RevealHolder(LostChain chain)
    {
        var def = chain.TraditionDef;
        if (def == null) return;
        chain.step = ChainStep.LastRevealed;
        var settlement = ChooseHolder();
        if (settlement == null)
        {
            MoveToNewSite(chain, chain.Count, "MakersMark_FragmentToSiteNoHolderText".Translate(def.LabelCap));
            return;
        }
        SetHolder(chain, settlement);
        Send(chain, "MakersMark_HolderRevealedLabel".Translate(def.LabelCap),
            "MakersMark_HolderRevealedText".Translate(def.LabelCap, settlement.LabelCap, settlement.Faction.Name, Price), settlement);
    }

    private static void SetHolder(LostChain chain, Settlement settlement)
    {
        chain.holder = settlement;
        chain.place = null;
        // A stock already made would not show the fragment until its next restock, up to 30 days away.
        var stock = settlement.trader?.GetDirectlyHeldThings();
        if (stock != null && stock.Count > 0 && !Alive(chain.waiting)) stock.TryAdd(MakeLast(chain));
    }

    private static LostFragment MakeLast(LostChain chain)
    {
        var fragment = LostFragments.Make(chain.TraditionDef, chain.Count);
        chain.waiting = fragment;
        return fragment;
    }

    /// <summary>The last fragment for a trader's stock: made only for the holder settlement, and only when no copy is in the world.</summary>
    public IEnumerable<Thing> StockFor(PlanetTile tile, Faction faction)
    {
        foreach (var chain in chains)
            if (chain.step == ChainStep.LastRevealed && chain.holder != null && chain.holder.Tile == tile && chain.holder.Faction == faction
                && chain.TraditionDef != null && !Alive(chain.waiting))
                yield return MakeLast(chain);
    }

    /// <summary>
    /// The holder's map is being made: the last fragment goes inside, taken out of the stock if it lies there, or made when no
    /// copy is in the world.
    /// </summary>
    public void PlaceAtHolder(Settlement settlement, Map map, CellRect rect)
    {
        foreach (var chain in chains)
        {
            if (chain.step != ChainStep.LastRevealed || chain.holder != settlement || chain.TraditionDef == null) continue;
            var fragment = chain.waiting;
            if (Alive(fragment))
            {
                if (fragment.Spawned || !(fragment.ParentHolder is Settlement_TraderTracker)) continue;
                fragment.holdingOwner.Remove(fragment);
            }
            else fragment = MakeLast(chain);
            var cells = rect.Cells.Where(c => c.InBounds(map) && c.Standable(map) && c.GetFirstItem(map) == null).ToList();
            var cell = cells.Where(c => c.Roofed(map)).RandomElementWithFallback(cells.RandomElementWithFallback(rect.CenterCell));
            if (!GenPlace.TryPlaceThing(fragment, cell, map, ThingPlaceMode.Near))
            {
                fragment.Destroy();
                chain.waiting = null;
            }
        }
    }

    /// <summary>Moves the chain on when the colony has its waiting fragment, and moves a fragment whose place is gone.</summary>
    private void Keep(LostChain chain)
    {
        var def = chain.TraditionDef;
        if (def == null) return;
        switch (chain.step)
        {
            case ChainStep.Found:
                if (Alive(chain.waiting) && chain.waiting.Number == chain.next && IsWithColony(chain.waiting))
                    NoteFound(def, chain.next);
                // Also when the reference went missing with a discarded map (not saved, so null after a load); a chain whose quest
                // could not be made never had a fragment to lose.
                else if (chain.questId >= 0 && !Alive(chain.waiting))
                    MoveToNewSite(chain, chain.next, "MakersMark_FragmentToSiteLostText".Translate(def.LabelCap, chain.next));
                break;
            case ChainStep.LastRevealed:
                if (Alive(chain.waiting) && IsWithColony(chain.waiting)) NoteAllFound(chain);
                else if (chain.holder != null)
                {
                    if (HolderLost(chain.holder)) OnHolderLost(chain);
                }
                else if (!Alive(chain.waiting))
                    MoveToNewSite(chain, chain.Count, "MakersMark_FragmentToSiteLostText".Translate(def.LabelCap, chain.Count));
                break;
        }
    }

    private void NoteAllFound(LostChain chain)
    {
        chain.step = ChainStep.AllFound;
        chain.holder = null;
        chain.place = null;
        chain.waiting = null;
        var def = chain.TraditionDef;
        Send(chain, "MakersMark_AllFragmentsLabel".Translate(def.LabelCap), "MakersMark_AllFragmentsText".Translate(def.LabelCap, chain.Count), GlobalTargetInfo.Invalid);
    }

    private void OnHolderLost(LostChain chain)
    {
        var def = chain.TraditionDef;
        var old = chain.holder;
        var faction = old.Faction;
        chain.holder = null;
        var fragment = chain.waiting;
        // Defeated by the colony with the fragment lying in the base: it stays in the ruins, under the colonists' feet.
        if (Alive(fragment) && fragment.MapHeld is Map map)
        {
            chain.place = map.Parent;
            Send(chain, "MakersMark_FragmentMovedLabel".Translate(def.LabelCap), "MakersMark_FragmentInRuinsText".Translate(def.LabelCap, old.LabelCap), map.Parent);
            return;
        }
        if (Alive(fragment)) fragment.Destroy();
        chain.waiting = null;
        Settlement other = null;
        if (faction != null && !faction.IsPlayer && !faction.defeated)
            other = HolderCandidates(faction).Where(s => s != old).OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(old.Tile, s.Tile)).FirstOrDefault();
        if (other != null)
        {
            SetHolder(chain, other);
            Send(chain, "MakersMark_FragmentMovedLabel".Translate(def.LabelCap),
                "MakersMark_FragmentToOtherBaseText".Translate(def.LabelCap, old.LabelCap, other.LabelCap, faction.Name, Price), other);
            return;
        }
        MoveToNewSite(chain, chain.Count, "MakersMark_FragmentToSiteHolderGoneText".Translate(def.LabelCap, old.LabelCap));
    }

    /// <summary>
    /// Puts a new copy of the chain's numbered fragment in a new ancient archive site near the colony and says so, with the moved
    /// letter's label unless one is given. When no tile is free it tries again on the next poll.
    /// </summary>
    private void MoveToNewSite(LostChain chain, int number, TaggedString text) =>
        MoveToNewSite(chain, number, "MakersMark_FragmentMovedLabel".Translate(chain.TraditionDef?.LabelCap ?? ""), text);

    private void MoveToNewSite(LostChain chain, int number, TaggedString label, TaggedString text)
    {
        var def = chain.TraditionDef;
        var partDef = LostChainDefOf.MakersMark_LostFragmentStash;
        if (def == null || partDef == null) return;
        if (!TileFinder.TryFindNewSiteTile(out var tile, 2, 15, selectLandmarkChance: 0f) && !TileFinder.TryFindNewSiteTile(out tile, 2, 60, selectLandmarkChance: 0f))
            return;
        if (Alive(chain.waiting) && !IsWithColony(chain.waiting)) chain.waiting.Destroy();
        var fragment = LostFragments.Make(def, number);
        var site = SiteMaker.MakeSite(partDef, tile, null);
        var part = site.parts.First(p => p.def == partDef);
        part.things = new ThingOwner<Thing>(part, oneStackOnly: false) { dontTickContents = true };
        part.things.TryAdd(fragment);
        var relicParts = RollSiteRelicParts();
        if (relicParts != null) part.things.TryAdd(relicParts);
        Find.WorldObjects.Add(site);
        chain.holder = null;
        chain.waiting = fragment;
        chain.place = site;
        Send(chain, label, text, site);
    }

    /// <summary>
    /// The relic parts a chain site may hold besides its fragment, by the XML chance and count: a stack, or null for none. The
    /// quest's site, each later site and a site a fragment moves to roll the same.
    /// </summary>
    public static Thing RollSiteRelicParts()
    {
        var settings = Settings;
        var relic = MakersMarkRelicDefOf.MakersMark_RelicPart;
        if (relic == null || !Rand.Chance(settings.siteRelicPartChance)) return null;
        var parts = ThingMaker.MakeThing(relic);
        parts.stackCount = System.Math.Max(1, settings.siteRelicPartCount.RandomInRange);
        return parts;
    }

    private static void Send(LostChain chain, TaggedString label, TaggedString text, GlobalTargetInfo target) =>
        Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.NeutralEvent, target.IsValid ? new LookTargets(target) : LookTargets.Invalid, null, chain.Quest);
}

/// <summary>
/// The lost chain quest's line on where the fragment the colony is after lies, and its look targets. Reads the chain,
/// which holds the state, so the line follows the fragment when it moves.
/// </summary>
public class QuestPart_LostHolder : QuestPart
{
    public string traditionDefName;

    private LostChain Chain =>
        traditionDefName == null ? null : LostChains.Current?.Of(DefDatabase<LostTraditionDef>.GetNamedSilentFail(traditionDefName));

    public override string DescriptionPart
    {
        get
        {
            var chain = Chain;
            if (chain == null) return null;
            switch (chain.step)
            {
                // The second fragment's own site is in the quest's description and the watch's line.
                case ChainStep.Found when chain.place != null && chain.next > 2:
                    return "MakersMark_QuestFragmentAt".Translate(chain.next, chain.place.LabelCap).Resolve();
                case ChainStep.LastRevealed when chain.holder != null:
                    return "MakersMark_QuestLastAtHolder".Translate(chain.holder.LabelCap, chain.holder.Faction?.Name ?? "", LostChains.Price, chain.Count).Resolve();
                case ChainStep.LastRevealed when chain.place != null:
                    return "MakersMark_QuestFragmentAt".Translate(chain.Count, chain.place.LabelCap).Resolve();
                case ChainStep.AllFound:
                    return "MakersMark_QuestStudyFragments".Translate().Resolve();
                default:
                    return null;
            }
        }
    }

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            var chain = Chain;
            if (chain?.holder != null && chain.holder.Spawned) yield return chain.holder;
            else if (chain?.place != null && chain.place.Spawned) yield return chain.place;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref traditionDefName, "traditionDefName");
    }
}

/// <summary>
/// Remembers which fragment the quest's site holds, so the chain can tell when it is lost with the site's map. Runs after the
/// site is made, in the lost chain quest.
/// </summary>
public class QuestNode_LostChainTrackSite : RimWorld.QuestGen.QuestNode
{
    protected override bool TestRunInt(RimWorld.QuestGen.Slate slate) => true;

    protected override void RunInt()
    {
        var slate = RimWorld.QuestGen.QuestGen.slate;
        var site = slate.Get<Site>("site");
        var chain = LostChains.Current?.Of(slate.Get<LostTraditionDef>("lostTradition"));
        var fragment = site?.parts.Where(p => p.things != null).SelectMany(p => p.things).OfType<LostFragment>().FirstOrDefault(f => f.Number == 2);
        if (chain == null || fragment == null) return;
        chain.waiting = fragment;
        chain.place = site;
    }
}

/// <summary>A trader sells the last fragment only at the settlement holding it (added to every trader kind by 1.7/Patches/LostFragmentStock.xml).</summary>
public class StockGenerator_LostFragment : StockGenerator
{
    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null) =>
        LostChains.Current?.StockFor(forTile, faction).ToList() ?? Enumerable.Empty<Thing>();

    public override bool HandlesThingDef(ThingDef thingDef) => thingDef != null && thingDef == LostFragmentDefOf.MakersMark_LostFragment;
}

/// <summary>The holder settlement's map, made when the colony attacks, has the last fragment inside.</summary>
[HarmonyPatch(typeof(GenStep_Settlement), "ScatterAt")]
public static class Patch_GenStep_Settlement_LostFragment
{
    public static void Postfix(Map map)
    {
        if (!(map?.Parent is Settlement settlement) || LostChains.Current == null) return;
        if (!MapGenerator.TryGetVar<CellRect>(GenStep_Settlement.RectVarName, out var rect)) return;
        LostChains.Current.PlaceAtHolder(settlement, map, rect);
    }
}

/// <summary>A fragment costs the player the price set in XML (lastFragmentPrice), whoever is trading.</summary>
[HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.GetPricePlayerBuy))]
public static class Patch_TradeUtility_FragmentPrice
{
    public static void Postfix(Thing thing, ref float __result)
    {
        if (thing is LostFragment) __result = LostChains.Settings.lastFragmentPrice;
    }
}
