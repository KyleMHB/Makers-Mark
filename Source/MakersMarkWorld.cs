using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// The world's Maker's Mark data: one <see cref="FactionData"/> per faction that can specialise. A faction rolls the first time
/// anything asks about it, and once at the first tick for the factions that exist then, so a faction added mid-game or to an
/// old save gets a specialty by the same rules. Rolls are seeded by the world seed and the faction, and are saved, so they never
/// change. Partial, so later features add their own world-level data in their own file.
/// </summary>
public sealed partial class MakersMarkWorld : WorldComponent
{
    private List<FactionData> factions = new List<FactionData>();
    private readonly Dictionary<int, FactionData> byFaction = new Dictionary<int, FactionData>();
    private bool swept;

    public MakersMarkWorld(World world) : base(world) { }

    /// <summary>The current world's data, or null outside a game.</summary>
    public static MakersMarkWorld Current => Find.World?.GetComponent<MakersMarkWorld>();

    public IReadOnlyList<FactionData> All => factions;

    /// <summary>True for factions that can specialise: other humanlike factions that exist for good and declare a tech level.</summary>
    public static bool CanSpecialise(Faction faction) =>
        faction != null && !faction.IsPlayer && !faction.Hidden && !faction.temporary && faction.def.humanlikeFaction
        && faction.def.techLevel != TechLevel.Undefined && faction.def.techLevel != TechLevel.Animal;

    /// <summary>The faction's data, rolling its specialty first if it has not been. Null for a faction that cannot specialise.</summary>
    public FactionData Get(Faction faction)
    {
        if (!CanSpecialise(faction)) return null;
        if (byFaction.TryGetValue(faction.loadID, out var data) && data.rolled) return data;
        if (data == null)
        {
            data = new FactionData(faction.loadID);
            factions.Add(data);
            byFaction[faction.loadID] = data;
        }
        Roll(faction, data);
        return data;
    }

    /// <summary>The faction's specialty, or null when it has none.</summary>
    public Tradition SpecialtyOf(Faction faction) => Get(faction)?.specialty;

    /// <summary>Rolls the specialty. Does nothing for a faction that already rolled.</summary>
    private void Roll(Faction faction, FactionData data)
    {
        data.rolled = true;
        var roll = SpecialtyRoller.Roll(faction.def.techLevel, Gen.HashCombineInt(world.info.Seed, faction.loadID), faction.def);
        data.specialty = roll is SpecialtyRoll r ? new Tradition(faction, r.Category, r.Bonus, r.Percent) : null;
    }

    public override void WorldComponentTick()
    {
        // Once, for the factions the world made. Factions added later roll on their first lookup.
        if (!swept)
        {
            swept = true;
            foreach (var faction in Find.FactionManager.AllFactionsListForReading) Get(faction);
        }
        TickRoster();
    }

    /// <summary>Hook for the master roster: builds and tidies rosters.</summary>
    partial void TickRoster();

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref factions, "makersMarkFactions", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            factions ??= new List<FactionData>();
            byFaction.Clear();
            foreach (var data in factions) byFaction[data.factionLoadId] = data;
        }
    }
}
