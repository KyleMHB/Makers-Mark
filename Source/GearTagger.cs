using MakerRecord;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// Puts a specialist faction's tradition tag on the gear it makes. Runs as a maker contributor, so it sees every item the
/// faction is credited with: what its pawns carry, what its traders sell, what its settlements hold.
/// </summary>
[StaticConstructorOnStartup]
public static class GearTagger
{
    /// <summary>Where the tagger runs among the contributors: after any that change who is credited.</summary>
    public const int Order = 100;

    static GearTagger()
    {
        MakerStampHook.Add(Contribute, Order);
    }

    private static void Contribute(MakerStamp stamp)
    {
        var faction = stamp.Faction;
        var thing = stamp.Thing;
        if (faction == null || thing == null || Find.World == null) return;
        var tradition = MakersMarkWorld.Current?.SpecialtyOf(faction);
        // Tags go on gear in the specialty at or below the faction's tech level, and never on unique or persona weapons.
        if (tradition == null || !tradition.AppliesTo(thing.def)) return;
        CompMakerTags.Of(thing)?.Add(tradition);
    }
}
