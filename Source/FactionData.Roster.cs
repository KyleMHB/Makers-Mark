using System.Collections.Generic;
using Verse;

namespace MakersMark;

/// <summary>One master on a faction's roster: the pawn and the tradition they carry, kept even if the faction goes.</summary>
public sealed class RosterMaster : IExposable
{
    public Pawn pawn;

    /// <summary>A copy of the faction's tradition when the master joined the roster.</summary>
    public Tradition tradition;

    /// <summary>
    /// True while the master is held prisoner. A held master stays on the roster, so a released one returns to it, but is not
    /// credited on gear, does not count toward the cap, and has already left a vacancy for a replacement.
    /// </summary>
    public bool held;

    public RosterMaster() { }

    public RosterMaster(Pawn pawn, Tradition tradition)
    {
        this.pawn = pawn;
        this.tradition = tradition;
    }

    /// <summary>True for a master who works for the faction now: on the roster and not held prisoner.</summary>
    public bool Active => !held && pawn != null && !pawn.Dead && !pawn.Discarded;

    public void ExposeData()
    {
        Scribe_References.Look(ref pawn, "makersMarkPawn");
        Scribe_Deep.Look(ref tradition, "makersMarkTradition");
        Scribe_Values.Look(ref held, "makersMarkHeld");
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

    private List<int> vacancies = new List<int>();

    /// <summary>
    /// The game tick each pending replacement is due, one per master who left. A replacement is made only while the roster is
    /// below its cap. See <see cref="MakersMarkWorld.MasterLeft"/>.
    /// </summary>
    public IReadOnlyList<int> Vacancies => vacancies;

    /// <summary>How many masters work for the faction now (not held, not dead).</summary>
    public int ActiveCount
    {
        get
        {
            int n = 0;
            foreach (var m in masters) if (m.Active) n++;
            return n;
        }
    }

    internal void AddVacancy(int dueTick) => vacancies.Add(dueTick);

    // The latest one is the most likely to be the vacancy this master left.
    internal void CancelVacancy()
    {
        if (vacancies.Count > 0) vacancies.RemoveAt(vacancies.Count - 1);
    }

    internal void RemoveVacancyAt(int index) => vacancies.RemoveAt(index);

    internal void ClearVacancies() => vacancies.Clear();

    partial void ExposeRoster()
    {
        // A discarded pawn is saved nowhere, so a reference to it would not resolve on load.
        if (Scribe.mode == LoadSaveMode.Saving) masters.RemoveAll(m => m.pawn == null || m.pawn.Discarded);
        Scribe_Values.Look(ref rosterBuilt, "makersMarkRosterBuilt");
        Scribe_Values.Look(ref rosterCap, "makersMarkRosterCap");
        Scribe_Collections.Look(ref masters, "makersMarkMasters", LookMode.Deep);
        Scribe_Collections.Look(ref vacancies, "makersMarkVacancies", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            masters ??= new List<RosterMaster>();
            masters.RemoveAll(m => m?.pawn == null);
            vacancies ??= new List<int>();
        }
    }
}
