using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// The lost traditions this world holds: a few drawn from the defs without repeats, each with its trait size rolled once. They
/// are drawn when the world is made, or on the first load of a save from before lost traditions. Drawing one does not teach it:
/// the colony learns a lost tradition through <see cref="ColonyTraditions.Learn"/>, like any other.
/// </summary>
public sealed class LostTraditions : WorldComponent
{
    /// <summary>How many lost traditions a world draws, at most as many as there are defs.</summary>
    public static int MinDrawn = 2, MaxDrawn = 4;

    private List<Tradition> drawn = new List<Tradition>();
    private bool hasDrawn;

    public LostTraditions(World world) : base(world) { }

    /// <summary>The current world's lost traditions, or null outside a game.</summary>
    public static LostTraditions Current => Find.World?.GetComponent<LostTraditions>();

    /// <summary>The world's lost traditions, in the order they were drawn.</summary>
    public IReadOnlyList<Tradition> Drawn => drawn;

    /// <summary>True once the world has drawn its lost traditions.</summary>
    public bool HasDrawn => hasDrawn;

    /// <summary>The world's draw of the lost tradition, or null when this world did not draw it.</summary>
    public Tradition Of(LostTraditionDef def) => def == null ? null : drawn.Find(t => t.lostDefName == def.defName);

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);
        // A new world, and a save from before lost traditions on its first load.
        if (!hasDrawn) Draw();
    }

    /// <summary>Draws the world's lost traditions, replacing any drawn before. Seeded by the world, as faction specialties are.</summary>
    public void Draw()
    {
        drawn = Roll(DefDatabase<LostTraditionDef>.AllDefsListForReading, Gen.HashCombineInt(world.info.Seed, 0x4C6F7374));
        hasDrawn = true;
    }

    /// <summary>
    /// <see cref="MinDrawn"/> to <see cref="MaxDrawn"/> of the defs, no def twice, each with its trait size rolled within its
    /// range. Fewer when there are fewer defs.
    /// </summary>
    public static List<Tradition> Roll(IEnumerable<LostTraditionDef> defs, int seed)
    {
        // Sorted, so the same seed draws the same traditions whatever order the defs loaded in.
        var pool = defs.Where(d => d.bonus != null).OrderBy(d => d.defName).ToList();
        Rand.PushState(seed);
        try
        {
            int count = Math.Min(pool.Count, Rand.RangeInclusive(MinDrawn, MaxDrawn));
            return pool.InRandomOrder().Take(count).Select(d => d.Roll()).ToList();
        }
        finally
        {
            Rand.PopState();
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref drawn, "makersMarkLostTraditions", LookMode.Deep);
        Scribe_Values.Look(ref hasDrawn, "makersMarkLostTraditionsDrawn", false);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) drawn ??= new List<Tradition>();
    }
}
