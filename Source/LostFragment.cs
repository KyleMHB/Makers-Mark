using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

[DefOf]
public static class LostFragmentDefOf
{
    public static ThingDef MakersMark_LostFragment;
    public static JobDef MakersMark_StudyFragments_Job;

    static LostFragmentDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(LostFragmentDefOf)); }
}

/// <summary>
/// One of the three fragments of a lost tradition: it names the tradition and its number. The def keeps it from being damaged,
/// burned or sold (Defs: no hit points, no flammability, no deterioration, tradeability Buyable so a settlement trader may sell it
/// to the player but the player cannot sell it back). Stack limit 1, so fragments never merge.
/// </summary>
public class LostFragment : ThingWithComps
{
    private string traditionDefName;
    private int number;

    /// <summary>The <see cref="LostTraditionDef.defName"/> this fragment belongs to.</summary>
    public string TraditionDefName => traditionDefName;

    /// <summary>Which of the tradition's fragments this is, 1 to <see cref="LostFragments.PerTradition"/>.</summary>
    public int Number => number;

    /// <summary>The tradition's def, or null when the def is gone.</summary>
    public LostTraditionDef TraditionDef => traditionDefName == null ? null : DefDatabase<LostTraditionDef>.GetNamedSilentFail(traditionDefName);

    public void Init(LostTraditionDef def, int number)
    {
        traditionDefName = def.defName;
        this.number = number;
    }

    // Moving a fragment in or out of play makes the once-per-tick map reading stale.
    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        LostFragments.Invalidate();
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        base.DeSpawn(mode);
        LostFragments.Invalidate();
    }

    public override string LabelNoCount =>
        traditionDefName == null ? base.LabelNoCount
            : "MakersMark_FragmentLabel".Translate(TraditionDef?.LabelCap.Resolve() ?? traditionDefName, number, LostFragments.PerTradition).Resolve();

    public override string GetInspectString()
    {
        var text = base.GetInspectString();
        var tradition = LostTraditions.Current?.Of(TraditionDef);
        float progress = tradition == null ? 0f : LostStudies.Current?.ProgressOf(tradition) ?? 0f;
        if (progress > 0f)
            text += (text.NullOrEmpty() ? "" : "\n") + "MakersMark_FragmentStudied".Translate(progress.ToStringPercent()).Resolve();
        return text;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref traditionDefName, "makersMarkFragmentTradition");
        Scribe_Values.Look(ref number, "makersMarkFragmentNumber");
    }
}

/// <summary>
/// Finding fragments and telling which numbers the colony holds. Quests that track fragments, and the study, read it.
/// A fragment is "held by the colony" when it lies on a player home map (spawned, carried, in a pawn's pack or a container) or
/// travels in a player caravan; one on a site map, in a trader's stock or in another faction's hands is not.
/// </summary>
public static class LostFragments
{
    /// <summary>How many fragments make up a tradition.</summary>
    public const int PerTradition = 3;

    /// <summary>A new fragment of the tradition, numbered 1 to <see cref="PerTradition"/>. Not placed anywhere.</summary>
    public static LostFragment Make(LostTraditionDef def, int number)
    {
        var fragment = (LostFragment)ThingMaker.MakeThing(LostFragmentDefOf.MakersMark_LostFragment);
        fragment.Init(def, number);
        return fragment;
    }

    /// <summary>Every fragment in the world's maps and caravans, of any tradition.</summary>
    public static List<LostFragment> All()
    {
        var found = new List<LostFragment>();
        if (LostFragmentDefOf.MakersMark_LostFragment == null) return found;
        var things = new List<Thing>();
        foreach (var map in Find.Maps) OnMap(map, things);
        foreach (var caravan in Find.WorldObjects.Caravans) AddCaravan(caravan, things);
        found.AddRange(things.OfType<LostFragment>().Distinct());
        return found;
    }

    /// <summary>Every fragment of the tradition, wherever it lies on a map or in a caravan.</summary>
    public static List<LostFragment> Of(LostTraditionDef def) => All().Where(f => f.TraditionDefName == def?.defName).ToList();

    /// <summary>The fragments the colony holds, of every tradition.</summary>
    public static List<LostFragment> HeldByColony()
    {
        var things = new List<Thing>();
        if (LostFragmentDefOf.MakersMark_LostFragment == null) return new List<LostFragment>();
        foreach (var map in Find.Maps)
            if (map.IsPlayerHome) OnMap(map, things);
        foreach (var caravan in Find.WorldObjects.Caravans)
            if (caravan.IsPlayerControlled) AddCaravan(caravan, things);
        return things.OfType<LostFragment>().Distinct().ToList();
    }

    /// <summary>The numbers (from 1) of the tradition's fragments the colony holds, each once.</summary>
    public static SortedSet<int> HeldNumbers(LostTraditionDef def) =>
        new SortedSet<int>(HeldByColony().Where(f => f.TraditionDefName == def?.defName).Select(f => f.Number));

    /// <summary>True when the colony holds all of the tradition's fragments.</summary>
    public static bool ColonyHoldsAll(LostTraditionDef def) => HeldNumbers(def).Count == PerTradition;

    private static int cachedTick = -1;

    public static void Invalidate() => cachedTick = -1;
    private static readonly Dictionary<Map, List<LostFragment>> heldOnMap = new Dictionary<Map, List<LostFragment>>();

    /// <summary>
    /// The fragments lying on one map, carried and packed ones included. Read once per tick per map, since work givers ask for
    /// it for every pawn that looks for work.
    /// </summary>
    public static List<LostFragment> HeldOn(Map map)
    {
        int tick = Find.TickManager?.TicksGame ?? 0;
        if (tick != cachedTick)
        {
            heldOnMap.Clear();
            cachedTick = tick;
        }
        if (heldOnMap.TryGetValue(map, out var cached)) return cached;
        var things = new List<Thing>();
        if (LostFragmentDefOf.MakersMark_LostFragment != null) OnMap(map, things);
        return heldOnMap[map] = things.OfType<LostFragment>().Distinct().ToList();
    }

    private static void OnMap(Map map, List<Thing> into) =>
        ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForDef(LostFragmentDefOf.MakersMark_LostFragment), into);

    private static void AddCaravan(Caravan caravan, List<Thing> into)
    {
        foreach (var thing in caravan.AllThings)
            if (thing is LostFragment) into.Add(thing);
    }
}
