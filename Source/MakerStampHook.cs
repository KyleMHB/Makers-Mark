using System;
using System.Collections.Generic;
using MakerRecord;
using Verse;

namespace MakersMark;

/// <summary>Changes what an item's maker record says while it is stamped. Edit the stamp's names in place.</summary>
public delegate void MakerContributor(MakerStamp stamp);

/// <summary>
/// The one Maker Record override Maker's Mark registers. Features plug in here with <see cref="Add"/> instead of registering
/// overrides of their own, so they run in a fixed order: ascending <c>order</c>, ties in the order they were added. Each
/// contributor sees what the earlier ones left. Contributors that credit a master set the names; contributors that tag an item
/// write to the item's own comp.
/// </summary>
/// <remarks>
/// A crafted item is stamped BEFORE its quality is set, so a contributor must not read quality; react to the quality being set
/// instead. Generated and traded gear already has its quality.
/// </remarks>
[StaticConstructorOnStartup]
public static class MakerStampHook
{
    /// <summary>The priority the override runs at in Maker Record, after the default of 0 so other mods' overrides go first.</summary>
    public const int OverridePriority = 100;

    private struct Entry
    {
        public MakerContributor Contributor;
        public int Order;
    }

    private static readonly List<Entry> contributors = new List<Entry>();

    static MakerStampHook()
    {
        MakerRecords.RegisterOverride(Run, OverridePriority);
    }

    /// <summary>Adds a contributor. Call once at startup, for example from a <c>[StaticConstructorOnStartup]</c> class.</summary>
    public static void Add(MakerContributor contributor, int order = 0)
    {
        if (contributor == null) throw new ArgumentNullException(nameof(contributor));
        int at = contributors.Count;
        while (at > 0 && contributors[at - 1].Order > order) at--;
        contributors.Insert(at, new Entry { Contributor = contributor, Order = order });
    }

    public static void Remove(MakerContributor contributor)
    {
        int at = contributors.FindIndex(e => e.Contributor == contributor);
        if (at >= 0) contributors.RemoveAt(at);
    }

    private static void Run(MakerStamp stamp)
    {
        foreach (var entry in contributors.ToArray())
        {
            try { entry.Contributor(stamp); }
            catch (Exception e) { Log.Error($"[Maker's Mark] A maker contributor threw an exception: {e}"); } // not translated
        }
    }
}
