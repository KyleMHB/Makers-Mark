using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// The traditions the colony has learned. There is no limit, and each is a copy of the tradition as it was, so it stays after
/// the master who taught it leaves or the faction is destroyed. Later features that teach a tradition (licenses, quest rewards)
/// call <see cref="Learn"/>; features that spend one (reforging) read <see cref="Known"/> and <see cref="KnownFor"/>.
/// Also holds how far each prisoner master's tradition has been learned.
/// </summary>
public sealed class ColonyTraditions : WorldComponent
{
    private List<Tradition> known = new List<Tradition>();
    private List<LearnProgress> progress = new List<LearnProgress>();

    /// <summary>The tick the colony last founded a speciality, which starts the year before it can change it.</summary>
    public int lastFoundedTick;

    public ColonyTraditions(World world) : base(world) { }

    /// <summary>The current world's colony traditions, or null outside a game.</summary>
    public static ColonyTraditions Current => Find.World?.GetComponent<ColonyTraditions>();

    /// <summary>Every tradition the colony knows, in the order they were learned.</summary>
    public IReadOnlyList<Tradition> Known => known;

    /// <summary>True when the colony knows the same faction's craft in the same category (the trait is not compared).</summary>
    public bool Knows(Tradition tradition) => tradition != null && known.Any(k => k.SameAs(tradition));

    /// <summary>
    /// Learns a copy of the tradition. Does nothing when the colony already knows it. Returns true when it was new.
    /// </summary>
    public bool Learn(Tradition tradition)
    {
        if (tradition == null || Knows(tradition)) return false;
        known.Add(tradition.Copy());
        if (Verse.Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
            Messages.Message((tradition.IsLost ? "MakersMark_LostTraditionLearned" : "MakersMark_TraditionLearned")
                .Translate(tradition.DisplayName, tradition.category.Label(), tradition.Describe()),
                MessageTypeDefOf.PositiveEvent, historical: false);
        return true;
    }

    /// <summary>
    /// The colony's current speciality of its own, or null before it has founded one. It is the latest version: earlier ones stay
    /// known, so masters still craft and reforge with them.
    /// </summary>
    public Tradition Speciality => known.Where(t => t.IsColony).OrderByDescending(t => t.version).FirstOrDefault();

    /// <summary>
    /// Founds the colony's own speciality in the category with the trait, its size rolled within the trait's range. It becomes
    /// the current speciality, one version after any the colony founded before, and a known tradition. Returns it. The speciality
    /// it replaces becomes a former one: its size drops to two thirds, rounded down, once. Gear already made keeps its tag's size,
    /// since a tag is a copy.
    /// </summary>
    public Tradition Found(GearCategory category, CraftBonusDef bonus)
    {
        if (bonus == null || !bonus.categories.Contains(category)) return null;
        int version = known.Where(t => t.IsColony).Select(t => t.version).DefaultIfEmpty(0).Max() + 1;
        var tradition = Tradition.ForColony(category, bonus, Rand.RangeInclusive(bonus.minPercent, bonus.maxPercent), version);
        var replaced = Speciality;
        if (replaced != null && !replaced.reduced)
        {
            replaced.percent = replaced.percent * 2 / 3;
            replaced.reduced = true;
        }
        known.Add(tradition);
        lastFoundedTick = Find.TickManager?.TicksGame ?? 0;
        if (Verse.Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
            Messages.Message("MakersMark_SpecialityFounded".Translate(tradition.category.Label(), tradition.Describe()),
                MessageTypeDefOf.PositiveEvent, historical: false);
        return tradition;
    }

    /// <summary>
    /// The known traditions the colony's masters may put on an item of this def: right category, at or below the colony's era or
    /// the faction's tech level, strongest first.
    /// </summary>
    public List<Tradition> KnownFor(ThingDef def) =>
        known.Where(t => t.AppliesForColony(def)).OrderByDescending(t => t.percent).ToList();

    private static TechLevel cachedEra;
    private static int cachedEraTick = -1;

    /// <summary>
    /// The colony's era: the higher of the player faction's starting tech level and the most advanced research it has finished.
    /// Worked out once per tick, since the reforge window asks for every row it draws.
    /// </summary>
    public static TechLevel ColonyEra
    {
        get
        {
            int tick = Find.TickManager?.TicksGame ?? 0;
            if (tick == cachedEraTick) return cachedEra;
            var era = Faction.OfPlayerSilentFail?.def.techLevel ?? TechLevel.Undefined;
            foreach (var project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                if (project.techLevel > era && project.IsFinished) era = project.techLevel;
            cachedEraTick = tick;
            return cachedEra = era;
        }
    }

    /// <summary>True when the pawn is a colonist master: the master trait, in the player's colony. Only they craft with faction tags.</summary>
    public static bool IsColonyMaster(Pawn pawn) =>
        pawn != null && pawn.Faction == Faction.OfPlayer && pawn.story?.traits != null
        && MakersMarkTraitDefOf.MakersMark_MasterCraftsman != null && pawn.story.traits.HasTrait(MakersMarkTraitDefOf.MakersMark_MasterCraftsman);

    /// <summary>How many sessions of talk a warden needs to learn a captured master's tradition: a few days at two a day.</summary>
    public static int SessionsNeeded = 6;

    /// <summary>
    /// The prisoner's tradition as a captured master, or null when the pawn is not one. A master the colony holds keeps their
    /// tradition after their faction is defeated and drops its roster, so wardens can still learn it.
    /// </summary>
    public static Tradition TraditionOf(Pawn prisoner) =>
        MakersMarkWorld.Current?.RosterEntryOf(prisoner)?.tradition
        ?? Current?.heldAfterDefeat.Find(h => h.pawn == prisoner && prisoner.IsPrisonerOfColony)?.tradition;

    // Captured masters whose faction was defeated while the colony held them: off every roster, but still able to teach.
    private List<HeldMaster> heldAfterDefeat = new List<HeldMaster>();

    static ColonyTraditions()
    {
        MakersMarkWorld.MasterLeftRoster += (entry, reason) =>
        {
            if (reason != RosterLeaveReason.FactionDefeated || entry.pawn?.IsPrisonerOfColony != true) return;
            var current = Current;
            if (current == null || current.heldAfterDefeat.Any(h => h.pawn == entry.pawn)) return;
            current.heldAfterDefeat.Add(new HeldMaster { pawn = entry.pawn, tradition = entry.tradition });
        };
    }

    public int SessionsDone(Pawn prisoner) => progress.Find(p => p.pawn == prisoner)?.sessions ?? 0;

    /// <summary>
    /// Counts one finished talking session with the captured master. On the last session the colony learns their tradition and
    /// true is returned.
    /// </summary>
    public bool AddSession(Pawn prisoner)
    {
        var tradition = TraditionOf(prisoner);
        if (tradition == null) return false;
        var entry = progress.Find(p => p.pawn == prisoner);
        if (entry == null) progress.Add(entry = new LearnProgress { pawn = prisoner });
        entry.sessions++;
        if (entry.sessions < SessionsNeeded) return false;
        progress.Remove(entry);
        Learn(tradition);
        return true;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref known, "makersMarkKnownTraditions", LookMode.Deep);
        Scribe_Values.Look(ref lastFoundedTick, "makersMarkLastFoundedTick");
        // Once released, recruited, sold or dead they no longer teach as prisoners, and a discarded pawn would not resolve on load.
        if (Scribe.mode == LoadSaveMode.Saving) heldAfterDefeat.RemoveAll(h => h.pawn == null || h.pawn.Discarded || !h.pawn.IsPrisonerOfColony);
        Scribe_Collections.Look(ref progress, "makersMarkLearnProgress", LookMode.Deep);
        Scribe_Collections.Look(ref heldAfterDefeat, "makersMarkHeldAfterDefeat", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            known ??= new List<Tradition>();
            progress ??= new List<LearnProgress>();
            progress.RemoveAll(p => p?.pawn == null || p.pawn.Discarded);
            heldAfterDefeat ??= new List<HeldMaster>();
            heldAfterDefeat.RemoveAll(h => h?.pawn == null);
        }
    }

    private sealed class HeldMaster : IExposable
    {
        public Pawn pawn;
        public Tradition tradition;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "makersMarkPawn");
            Scribe_Deep.Look(ref tradition, "makersMarkTradition");
        }
    }

    private sealed class LearnProgress : IExposable
    {
        public Pawn pawn;
        public int sessions;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "makersMarkPawn");
            Scribe_Values.Look(ref sessions, "makersMarkSessions");
        }
    }
}

/// <summary>A master who joins the colony by any route (recruited prisoner, quest joiner, trade) teaches their tradition at once.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction), new[] { typeof(Faction), typeof(Pawn) })]
public static class Patch_Pawn_SetFaction_LearnFromMaster
{
    // A prefix: by the postfix the pawn has left the faction and the roster maintenance may already have dropped them.
    public static void Prefix(Pawn __instance, Faction newFaction)
    {
        if (newFaction == null || !newFaction.IsPlayer || __instance.Faction == newFaction) return;
        var tradition = ColonyTraditions.TraditionOf(__instance);
        if (tradition != null) ColonyTraditions.Current?.Learn(tradition);
    }
}

/// <summary>
/// Puts the colony's own specialities on gear a colony master crafts. Tradition tags go on at the stamp, which happens before
/// the item's quality is set; how many fit is the tag comp's business.
/// </summary>
[StaticConstructorOnStartup]
public static class MasterCrafting
{
    /// <summary>Where it runs among the stamp contributors: after crediting (20), before the faction tagger (100).</summary>
    public const int Order = 60;

    static MasterCrafting()
    {
        MakerStampHook.Add(Contribute, Order);
    }

    private static void Contribute(MakerStamp stamp)
    {
        var thing = stamp.Thing;
        if (thing == null || !ColonyTraditions.IsColonyMaster(stamp.Crafter)) return;
        var colony = ColonyTraditions.Current;
        var tags = CompMakerTags.Of(thing);
        if (colony == null || tags == null) return;
        // Only the colony's own specialities, current and former. A learned faction tradition goes on by reforging, which spends a seal.
        foreach (var tradition in SpreadFirst(colony.KnownFor(thing.def).Where(t => t.IsColony))) tags.AddBeforeQuality(tradition);
    }

    /// <summary>
    /// The order to add traditions to an item whose slot count is not known yet (it is trimmed from the end once quality is set).
    /// Strongest first, but a tradition that changes a stat no earlier one does goes ahead of one that only repeats a stat: tags on
    /// different stats stack in full and repeats shrink to half and a quarter, so with few slots the spread is worth more than the
    /// strongest few. Takes the traditions strongest first.
    /// </summary>
    public static List<Tradition> SpreadFirst(IEnumerable<Tradition> strongestFirst)
    {
        var ordered = new List<Tradition>();
        var repeats = new List<Tradition>();
        foreach (var tradition in strongestFirst)
        {
            var bonus = tradition.Bonus;
            if (bonus == null || !ordered.Any(o => o.Bonus != null && CompMakerTags.SameStat(o.Bonus, bonus))) ordered.Add(tradition);
            else repeats.Add(tradition);
        }
        ordered.AddRange(repeats);
        return ordered;
    }
}
