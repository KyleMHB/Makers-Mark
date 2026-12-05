using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>One trait of a reforge order: this known tradition, in this filled slot, or -1 for a free slot.</summary>
public sealed class ReforgePick : IExposable
{
    public Tradition tradition;
    public int slot = -1;

    public ReforgePick() { }

    public ReforgePick(Tradition tradition, int slot)
    {
        this.tradition = tradition;
        this.slot = slot;
    }

    public bool SameAs(ReforgePick other) => other != null && other.slot == slot && tradition.SameAs(other.tradition);

    public void ExposeData()
    {
        Scribe_Deep.Look(ref tradition, "makersMarkTradition");
        Scribe_Values.Look(ref slot, "makersMarkSlot", -1);
    }
}

/// <summary>
/// A reforge a player has asked for: one item and the traits to put on it, replacements first. A master carries out one pick
/// per job; the order stays until the last is done.
/// </summary>
public sealed class ReforgeOrder : IExposable
{
    public Thing item;
    public List<ReforgePick> picks = new List<ReforgePick>();

    public void ExposeData()
    {
        Scribe_References.Look(ref item, "makersMarkItem");
        Scribe_Collections.Look(ref picks, "makersMarkPicks", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            // Saves from 0.1.0 hold one tradition and slot on the order itself: read them as its only pick.
            Tradition legacy = null;
            int legacySlot = -1;
            Scribe_Deep.Look(ref legacy, "makersMarkTradition");
            Scribe_Values.Look(ref legacySlot, "makersMarkSlot", -1);
            picks ??= new List<ReforgePick>();
            if (picks.Count == 0 && legacy != null) picks.Add(new ReforgePick(legacy, legacySlot));
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            picks ??= new List<ReforgePick>();
            picks.RemoveAll(p => p?.tradition == null);
        }
    }
}

/// <summary>The reforges waiting for a master. An order outlives its designation (picking the item up removes that).</summary>
public sealed class ReforgeOrders : WorldComponent
{
    private List<ReforgeOrder> orders = new List<ReforgeOrder>();

    public ReforgeOrders(World world) : base(world) { }

    public static ReforgeOrders Current => Find.World?.GetComponent<ReforgeOrders>();

    public IReadOnlyList<ReforgeOrder> All => orders;

    public ReforgeOrder OrderFor(Thing item) => orders.Find(o => o.item == item);

    /// <summary>Asks for the reforge, replacing any earlier order on the item, and marks the item for the masters.</summary>
    public void Place(Thing item, Tradition tradition, int slot) => Place(item, new List<ReforgePick> { new ReforgePick(tradition, slot) });

    /// <summary>Asks for several traits at once, replacements first, replacing any earlier order on the item.</summary>
    public void Place(Thing item, List<ReforgePick> picks)
    {
        Cancel(item);
        if (picks.NullOrEmpty()) return;
        orders.Add(new ReforgeOrder { item = item, picks = picks.OrderBy(p => p.slot < 0).ToList() });
        Mark(item);
    }

    /// <summary>Takes a carried-out pick off the order, and the order itself once nothing is left.</summary>
    public void Done(Thing item, ReforgePick pick)
    {
        var order = OrderFor(item);
        order?.picks.Remove(pick);
        if (order == null || order.picks.Count == 0) Cancel(item);
    }

    public void Cancel(Thing item)
    {
        orders.RemoveAll(o => o.item == item);
        var map = item?.Map;
        var designation = map?.designationManager.DesignationOn(item, MakersMarkSealDefOf.MakersMark_Reforge);
        if (designation != null) map.designationManager.RemoveDesignation(designation);
    }

    /// <summary>Puts the designation on a spawned item that has an order and lost it by being picked up and put down.</summary>
    public void Notify_Spawned(Thing item)
    {
        if (OrderFor(item) != null) Mark(item);
    }

    private static void Mark(Thing item)
    {
        var map = item?.Map;
        if (map == null || map.designationManager.DesignationOn(item, MakersMarkSealDefOf.MakersMark_Reforge) != null) return;
        map.designationManager.AddDesignation(new Designation(item, MakersMarkSealDefOf.MakersMark_Reforge));
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref orders, "makersMarkReforgeOrders", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            orders ??= new List<ReforgeOrder>();
            orders.RemoveAll(o => o?.item == null || o.item.Destroyed || o.picks.NullOrEmpty());
        }
    }
}

/// <summary>Marks a work table as a place to reforge gear (Patches/ReforgeBenches.xml). Add it to a modded bench's def, or patch it in.</summary>
public class ReforgeBenchExtension : DefModExtension { }

/// <summary>
/// Reforging: a colony master adds a known tradition's tag to a piece of gear at a smithy. It costs materials scaled by the
/// gear's market value, work time and one seal of the tradition's faction (none for the colony's own). It takes a free slot or overwrites a filled one, and
/// the gear's quality is untouched. Orders are placed from the gear's Reforge button and carried out by
/// <see cref="JobDriver_Reforge"/>.
/// </summary>
public static class Reforging
{
    /// <summary>The share of the gear's market value spent on materials.</summary>
    public static float MaterialShare = 0.25f;

    /// <summary>Work ticks per silver of the gear's market value, clamped to <see cref="MinWork"/> .. <see cref="MaxWork"/>.</summary>
    public static float WorkPerValue = 3f;
    public static float MinWork = 600f;
    public static float MaxWork = 5000f;

    /// <summary>A bench that carries <see cref="ReforgeBenchExtension"/>: the vanilla smithies, machining table and tailoring benches, plus whatever other mods mark.</summary>
    public static bool IsBench(ThingDef def) => def != null && def.HasModExtension<ReforgeBenchExtension>();

    private static readonly Dictionary<ThingDef, List<ThingDef>> benchesFor = new Dictionary<ThingDef, List<ThingDef>>();

    /// <summary>
    /// The benches and spots that can reforge this gear: those with a recipe that makes it, so a rifle goes to the machining
    /// table and not the smithy. Gear no recipe makes (loot only) falls back to the benches marked with <see cref="ReforgeBenchExtension"/>.
    /// </summary>
    public static List<ThingDef> BenchesFor(ThingDef item)
    {
        if (item == null) return new List<ThingDef>();
        if (benchesFor.TryGetValue(item, out var benches)) return benches;
        benches = DefDatabase<RecipeDef>.AllDefsListForReading
            .Where(r => r.products != null && r.products.Any(p => p.thingDef == item))
            .SelectMany(r => r.AllRecipeUsers)
            .Where(b => b.building != null)
            .Distinct().ToList();
        if (benches.Count == 0) benches = DefDatabase<ThingDef>.AllDefsListForReading.Where(IsBench).ToList();
        benchesFor[item] = benches;
        return benches;
    }

    public static bool CanReforgeAt(ThingDef bench, ThingDef item) => bench != null && BenchesFor(item).Contains(bench);

    /// <summary>True when the bench can reforge this gear and can be worked at now: built, powered and fuelled where it needs to be.</summary>
    public static bool BenchReady(Thing bench, Thing item)
    {
        if (bench == null || item == null || !bench.Spawned || !CanReforgeAt(bench.def, item.def)) return false;
        var power = bench.TryGetComp<CompPowerTrader>();
        if (power != null && !power.PowerOn) return false;
        var fuel = bench.TryGetComp<CompRefuelable>();
        return fuel == null || fuel.HasFuel;
    }

    /// <summary>The materials a reforge of this gear uses up: what it is made of, else the first thing in its cost list.</summary>
    public static ThingDefCountClass Cost(Thing item)
    {
        ThingDef material = item.Stuff
            ?? item.def.costList?.FirstOrDefault(c => c.thingDef != null)?.thingDef
            ?? (item.def.IsWeapon ? ThingDefOf.Steel : ThingDefOf.Cloth);
        float unit = Math.Max(0.01f, material.BaseMarketValue);
        int count = Math.Max(1, (int)Math.Ceiling(item.MarketValue * MaterialShare / unit));
        return new ThingDefCountClass(material, count);
    }

    public static float WorkFor(Thing item) => Math.Max(MinWork, Math.Min(MaxWork, item.MarketValue * WorkPerValue));

    /// <summary>
    /// Whether this tradition can go in this slot of this gear: the gear takes tags (not a unique or persona weapon), the colony
    /// knows the tradition, it is the gear's category and not above both the colony's era and the faction's tech level, its trait
    /// changes the gear, and the slot fits. Does not look
    /// at seals, materials or masters; see <see cref="CheckAll"/>.
    /// </summary>
    public static AcceptanceReport Check(Thing item, Tradition tradition, int slot)
    {
        var tags = CompMakerTags.Of(item);
        if (tags == null || tradition == null) return "MakersMark_ReforgeNoTags".Translate();
        if (ColonyTraditions.Current?.Knows(tradition) != true) return "MakersMark_ReforgeNotKnown".Translate();
        if (GearClassifier.Classify(item.def) != tradition.category) return "MakersMark_ReforgeWrongCategory".Translate(tradition.category.Label());
        // Era first: gear both too advanced and unchanged by the trait is refused for the era, as before this check existed.
        if (!tradition.WithinColonyReach(item.def)) return "MakersMark_ReforgeTooAdvanced".Translate();
        if (!tradition.Affects(item.def)) return "MakersMark_ReforgeNoEffect".Translate(tradition.Describe());
        if (!tradition.AppliesForColony(item.def)) return "MakersMark_ReforgeNoTags".Translate();
        if (tags.Has(tradition)) return "MakersMark_ReforgeHasTag".Translate();
        if (slot < 0) return tags.HasFreeSlot ? AcceptanceReport.WasAccepted : "MakersMark_ReforgeNoFreeSlot".Translate();
        return slot < Math.Min(tags.Tags.Count, tags.SlotCapacity) ? AcceptanceReport.WasAccepted : "MakersMark_ReforgeNoSlot".Translate();
    }

    /// <summary>How much of the material lies on the map, not forbidden, wherever it is stored.</summary>
    public static int MaterialsOn(Map map, ThingDef def) =>
        map.listerThings.ThingsOfDef(def).Where(t => !t.IsForbidden(Faction.OfPlayer)).Sum(t => t.stackCount);

    public static bool HasMaster() => PawnsFinder.AllMaps_FreeColonists.Any(ColonyTraditions.IsColonyMaster);

    /// <summary>True when the map has a bench a master could reforge this gear at now.</summary>
    public static bool HasReadyBench(Map map, Thing item) =>
        map != null && map.listerBuildings.allBuildingsColonist.Any(b => BenchReady(b, item) && !b.IsForbidden(Faction.OfPlayer));

    /// <summary>Everything a reforge needs to be possible now: <see cref="Check"/>, a master, a seal and enough materials on the item's map.</summary>
    public static AcceptanceReport CheckAll(Thing item, Tradition tradition, int slot, Map map)
    {
        var report = Check(item, tradition, slot);
        if (!report.Accepted) return report;
        if (!HasMaster()) return "MakersMark_ReforgeNoMaster".Translate();
        return CheckSupplies(item, tradition, map);
    }

    /// <summary>True when the map holds this many of the tradition's supply (its seal or relic part), or the tradition needs none (the colony's own).</summary>
    public static bool HasSupply(Map map, Tradition tradition, int count = 1) => !tradition.NeedsSupply || tradition.SupplyCount(map) >= count;

    /// <summary>The reason a reforge with this tradition lacks its seal or relic part.</summary>
    public static TaggedString NoSupplyReason(Tradition tradition) =>
        tradition.NeedsRelicPart ? "MakersMark_ReforgeNoRelicPart".Translate() : "MakersMark_ReforgeNoSeal".Translate(tradition.DisplayName);

    /// <summary>The seal or relic part, and the materials a reforge of this gear with this tradition needs, on the map.</summary>
    public static AcceptanceReport CheckSupplies(Thing item, Tradition tradition, Map map)
    {
        if (!HasSupply(map, tradition)) return NoSupplyReason(tradition);
        var cost = Cost(item);
        if (map != null && MaterialsOn(map, cost.thingDef) < cost.count)
            return "MakersMark_ReforgeNoMaterials".Translate(cost.thingDef.label, cost.count);
        return AcceptanceReport.WasAccepted;
    }

    /// <summary>
    /// Finishes a reforge the pawn has everything for: spends one seal and the materials from their inventory, writes the tag
    /// and puts the gear down at the bench. Returns false (changing nothing) when something has gone missing.
    /// </summary>
    public static bool Complete(Pawn pawn, Thing item, Thing bench)
    {
        var order = ReforgeOrders.Current?.OrderFor(item);
        var tags = CompMakerTags.Of(item);
        if (order == null || tags == null) return false;
        var cost = Cost(item);
        var pack = pawn.inventory.innerContainer;
        // The job fetched one faction's seal, a lost tradition's relic part, or nothing for the colony's own tradition: the pick it
        // was for is the first that can go on now and whose supply, if it needs one, is in the pack.
        var pick = order.picks.FirstOrDefault(p => Check(item, p.tradition, p.slot).Accepted
            && (!p.tradition.NeedsSupply || pack.Any(p.tradition.IsSupply)));
        if (pick == null) return false;
        var supply = pick.tradition.NeedsSupply ? pack.First(pick.tradition.IsSupply) : null;
        if (pack.Where(t => t.def == cost.thingDef).Sum(t => t.stackCount) < cost.count) return false;

        bool applied = pick.slot < 0 ? tags.Add(pick.tradition) : tags.Overwrite(pick.slot, pick.tradition);
        if (!applied) return false;
        if (supply != null) Spend(pack, supply, 1);
        int left = cost.count;
        foreach (var stack in pack.Where(t => t.def == cost.thingDef).ToList())
        {
            if (left <= 0) break;
            int take = Math.Min(left, stack.stackCount);
            Spend(pack, stack, take);
            left -= take;
        }
        ReforgeOrders.Current.Done(item, pick);
        Messages.Message("MakersMark_ReforgeDone".Translate(item.LabelCap, pick.tradition.DisplayName, pick.tradition.category.Label(), pick.tradition.Describe()),
            item, MessageTypeDefOf.PositiveEvent, historical: false);
        return true;
    }

    private static void Spend(ThingOwner pack, Thing stack, int count)
    {
        if (count >= stack.stackCount) { pack.Remove(stack); stack.Destroy(); }
        else stack.SplitOff(count).Destroy();
    }

    /// <summary>The Reforge and Cancel buttons of a spawned piece of gear that can take a known tradition.</summary>
    public static IEnumerable<Gizmo> Gizmos(Thing item)
    {
        var colony = ColonyTraditions.Current;
        var orders = ReforgeOrders.Current;
        if (colony == null || orders == null || !item.Spawned || CompMakerTags.Of(item) == null || item.Faction != Faction.OfPlayer && item.Faction != null) yield break;
        bool ordered = orders.OrderFor(item) != null;
        if (!ordered && (!item.def.IsWeapon && !item.def.IsApparel || !colony.KnownFor(item.def).Any())) yield break;
        // With an order the window opens on it, to change it or cancel it there; the quick Cancel stays beside it.
        yield return new Command_Action
        {
            defaultLabel = "MakersMark_ReforgeGizmo".Translate(),
            defaultDesc = (ordered ? "MakersMark_ReforgeGizmoOrderedDesc" : "MakersMark_ReforgeGizmoDesc").Translate(),
            icon = ReforgeIcon,
            action = () => Find.WindowStack.Add(new Dialog_Reforge(item)),
        };
        if (ordered)
            yield return new Command_Action
            {
                defaultLabel = "MakersMark_ReforgeCancel".Translate(),
                defaultDesc = "MakersMark_ReforgeCancelDesc".Translate(),
                icon = ReforgeIcon,
                action = () => orders.Cancel(item),
            };
    }

    private static UnityEngine.Texture2D reforgeIcon;
    private static UnityEngine.Texture2D ReforgeIcon => reforgeIcon ??= ContentFinder<UnityEngine.Texture2D>.Get("Designations/MakersMark_Reforge");

    /// <summary>Places the order and says so: what the Reforge window's button does.</summary>
    public static void Order(Thing item, Tradition tradition, int slot) => Order(item, new List<ReforgePick> { new ReforgePick(tradition, slot) });

    public static void Order(Thing item, List<ReforgePick> picks)
    {
        if (picks.NullOrEmpty()) return;
        ReforgeOrders.Current.Place(item, picks);
        var first = picks[0].tradition;
        string text = picks.Count == 1
            ? "MakersMark_ReforgeOrdered".Translate(item.LabelCap, first.DisplayName, first.category.Label())
            : "MakersMark_ReforgeOrderedMany".Translate(item.LabelCap, picks.Count);
        Messages.Message(text, item, MessageTypeDefOf.TaskCompletion, historical: false);
    }

    /// <summary>
    /// Everything a whole order needs to be placed now: each pick fits its slot, no faction twice, a master, a seal of each
    /// faction and the materials for every pick on the map. Two versions of the colony's own tradition count as different
    /// traditions, and neither needs a seal.
    /// </summary>
    public static AcceptanceReport CheckOrder(Thing item, List<ReforgePick> picks, Map map)
    {
        if (picks.NullOrEmpty()) return false;
        foreach (var pick in picks)
        {
            var report = Check(item, pick.tradition, pick.slot);
            if (!report.Accepted) return report;
            // One item, so one category: the same tradition is the same faction and version, or the same lost tradition.
            if (picks.Count(p => p.tradition.SameAs(pick.tradition)) > 1)
                return "MakersMark_ReforgeHasTag".Translate();
        }
        if (!HasMaster()) return "MakersMark_ReforgeNoMaster".Translate();
        // Seals first, then relic parts, so the first thing named missing is the same whichever order the picks came in. Every
        // pick needs one supply, shared with the picks that spend the same one (a faction's seals, or the relic parts).
        foreach (var pick in picks.OrderBy(p => p.tradition.NeedsRelicPart))
        {
            int needed = picks.Count(p => p.tradition.SharesSupplyWith(pick.tradition));
            if (HasSupply(map, pick.tradition, needed)) continue;
            return needed > 1 && pick.tradition.SupplyCount(map) > 0 ? "MakersMark_ReforgeNotEnoughRelicParts".Translate(needed) : NoSupplyReason(pick.tradition);
        }
        var cost = Cost(item);
        if (map != null && MaterialsOn(map, cost.thingDef) < cost.count * picks.Count)
            return "MakersMark_ReforgeNoMaterials".Translate(cost.thingDef.label, cost.count * picks.Count);
        return AcceptanceReport.WasAccepted;
    }

    /// <summary>Every choice the Reforge window offers, flat: for each known tradition the gear can take, adding to a free slot (if any) and overwriting each filled slot. The developer tests read it.</summary>
    public static List<FloatMenuOption> Options(Thing item)
    {
        var options = new List<FloatMenuOption>();
        var tags = CompMakerTags.Of(item);
        foreach (var tradition in ColonyTraditions.Current.KnownFor(item.def))
        {
            if (tags.Has(tradition)) continue;
            // A free slot is offered as well as every filled one, since a filled slot can always be overwritten.
            if (tags.HasFreeSlot) options.Add(Option(item, tradition, -1, "MakersMark_ReforgeAdd".Translate(item.LabelNoCount, tradition.DisplayName, tradition.category.Label(), tradition.Describe(), "")));
            for (int i = 0; i < Math.Min(tags.Tags.Count, tags.SlotCapacity); i++)
            {
                var old = tags.Tags[i];
                string oldText = old.DisplayName + " " + old.category.Label() + " (" + old.Describe() + ")";
                options.Add(Option(item, tradition, i, "MakersMark_ReforgeReplace".Translate(item.LabelNoCount, tradition.DisplayName, tradition.category.Label(), tradition.Describe(), oldText)));
            }
        }
        if (options.Count == 0) options.Add(new FloatMenuOption("MakersMark_ReforgeNone".Translate(), null));
        return options;
    }

    private static FloatMenuOption Option(Thing item, Tradition tradition, int slot, string label)
    {
        var report = CheckAll(item, tradition, slot, item.Map);
        if (!report.Accepted) return new FloatMenuOption(label + " (" + report.Reason + ")", null);
        return new FloatMenuOption(label, () => Order(item, tradition, slot));
    }
}

