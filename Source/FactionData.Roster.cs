using System.Collections.Generic;
using Verse;

namespace MakersMark;

/// <summary>One master on a faction's roster: the pawn and the tradition they carry, kept even if the faction goes.</summary>
public sealed class RosterMaster : IExposable
{
    public Pawn pawn;

    /// <summary>A copy of the faction's tradition when the master joined the roster.</summary>
    public Tradition tradition;

    public RosterMaster() { }

    public RosterMaster(Pawn pawn, Tradition tradition)
    {
        this.pawn = pawn;
        this.tradition = tradition;
    }

    public void ExposeData()
    {
        Scribe_References.Look(ref pawn, "makersMarkPawn");
        Scribe_Deep.Look(ref tradition, "makersMarkTradition");
    }
}

public sealed partial class FactionData
{
    /// <summary>True once the faction's first roster has been built. An empty roster after that means its masters are gone.</summary>
    public bool rosterBuilt;

    /// <summary>How many masters the faction keeps (1-3), rolled when the roster is built.</summary>
    public int rosterCap;

    private List<RosterMaster> masters = new List<RosterMaster>();

    /// <summary>The faction's roster masters. Change it through <see cref="MakersMarkWorld.AddMaster"/> and <see cref="MakersMarkWorld.RemoveMaster"/>.</summary>
    public IReadOnlyList<RosterMaster> Masters => masters;

    internal void AddEntry(RosterMaster master) => masters.Add(master);

    internal bool RemoveEntry(Pawn pawn) => masters.RemoveAll(m => m.pawn == pawn) > 0;

    partial void ExposeRoster()
    {
        // A discarded pawn is saved nowhere, so a reference to it would not resolve on load.
        if (Scribe.mode == LoadSaveMode.Saving) masters.RemoveAll(m => m.pawn == null || m.pawn.Discarded);
        Scribe_Values.Look(ref rosterBuilt, "makersMarkRosterBuilt");
        Scribe_Values.Look(ref rosterCap, "makersMarkRosterCap");
        Scribe_Collections.Look(ref masters, "makersMarkMasters", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            masters ??= new List<RosterMaster>();
            masters.RemoveAll(m => m?.pawn == null);
        }
    }
}
