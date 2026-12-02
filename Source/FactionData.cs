using Verse;

namespace MakersMark;

/// <summary>
/// What Maker's Mark keeps about one faction. Partial, so later features add their own fields (the master roster, ...) in their
/// own file and expose them from <see cref="ExposeExtras"/>'s partial hooks, without touching this file.
/// </summary>
public sealed partial class FactionData : IExposable
{
    /// <summary><see cref="RimWorld.Faction.loadID"/> of the faction.</summary>
    public int factionLoadId;

    /// <summary>True once the faction's specialty has been rolled. A faction that rolled no specialty stays that way.</summary>
    public bool rolled;

    /// <summary>The faction's specialty and trait, or null when it is not a specialist.</summary>
    public Tradition specialty;

    public FactionData() { }

    public FactionData(int factionLoadId) { this.factionLoadId = factionLoadId; }

    public void ExposeData()
    {
        Scribe_Values.Look(ref factionLoadId, "makersMarkFactionId");
        Scribe_Values.Look(ref rolled, "makersMarkRolled");
        Scribe_Deep.Look(ref specialty, "makersMarkSpecialty");
        ExposeExtras();
    }

    /// <summary>Saves the fields later features add. Each feature implements its own hook in a partial of this class.</summary>
    private void ExposeExtras()
    {
        ExposeRoster();
    }

    /// <summary>Hook for the master roster (ticket 04): save its fields here.</summary>
    partial void ExposeRoster();
}
