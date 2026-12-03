using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>Why a master left their faction's roster.</summary>
public enum RosterLeaveReason
{
    /// <summary>Died, or the pawn is gone from the game.</summary>
    Died,

    /// <summary>Joined another faction: recruited, enslaved, hired, bought or taken in by a quest.</summary>
    Joined,

    /// <summary>Held prisoner. The master stays on the roster, marked held, and returns to it when released.</summary>
    Prisoner,

    /// <summary>The faction was defeated or is gone. No replacement follows.</summary>
    FactionDefeated,
}

/// <summary>
/// Roster lifecycle: a master who dies, joins another faction or is held prisoner leaves a vacancy that a new master fills after
/// <see cref="ReplacementCooldown"/>, up to the roster's cap. A released master goes back on the roster. A defeated faction's
/// roster is dropped for good. Items and traditions are untouched: they keep names and copies, never the pawns.
/// </summary>
public sealed partial class MakersMarkWorld
{
    /// <summary>How long a faction takes to replace a master who left: about one in-game year.</summary>
    public static int ReplacementCooldown = GenDate.TicksPerYear;

    /// <summary>Raised whenever a master leaves a roster, after the roster has changed. The entry keeps the master's tradition.</summary>
    public static event Action<RosterMaster, RosterLeaveReason> MasterLeftRoster;

    /// <summary>
    /// Records that a master left their roster, and starts the cooldown for a replacement. The single way out of a roster: the
    /// periodic check uses it for deaths, faction changes and captures, and features that hand a master to the player call it
    /// too. A prisoner stays on the roster, marked held. Calling it again for the same master changes nothing.
    /// For a master joining the player, call it after <c>SetFaction</c>: the teach-on-join prefix finds the tradition through
    /// <see cref="RosterEntryOf"/>, which is empty once this has run. Or teach from the entry this returns.
    /// </summary>
    /// <returns>The master's roster entry, or null when the pawn was not on a roster.</returns>
    public RosterMaster MasterLeft(Pawn pawn, RosterLeaveReason reason)
    {
        var data = factions.FirstOrDefault(d => d.Masters.Any(m => m.pawn == pawn));
        if (data == null) return null;
        var entry = data.Masters.First(m => m.pawn == pawn);
        bool wasActive = !entry.held;
        if (reason == RosterLeaveReason.Prisoner)
        {
            if (entry.held) return entry;
            entry.held = true;
        }
        else RemoveMaster(data, pawn);
        // A held master already left a vacancy when captured.
        if (wasActive && reason != RosterLeaveReason.FactionDefeated)
            data.AddVacancy(Find.TickManager.TicksGame + ReplacementCooldown);
        MasterLeftRoster?.Invoke(entry, reason);
        return entry;
    }

    /// <summary>
    /// A held master who was released works for the faction again, and the vacancy they left is cancelled. When the faction already
    /// made a replacement while they were held, the roster would be over its cap: the returning master keeps their place (a
    /// released master goes back on the roster) and the newest replacement is taken off it, becoming an ordinary world pawn.
    /// </summary>
    public void MasterReturned(FactionData data, RosterMaster entry)
    {
        if (!entry.held) return;
        entry.held = false;
        SettleReturn(data, entry);
    }

    /// <summary>
    /// A master who was enslaved by the player and has gone back to their faction, by being freed or imprisoned, rejoins its roster
    /// as a released master does. Nothing happens when the faction has no roster or the pawn is already on it.
    /// </summary>
    public void MasterRejoined(Pawn pawn, Faction faction)
    {
        if (pawn == null || pawn.Dead || faction == null || faction.defeated) return;
        var data = Get(faction);
        if (data?.specialty == null || !data.rosterBuilt || IsRosterMaster(pawn)) return;
        AddMaster(data, pawn);
        SettleReturn(data, data.Masters.First(m => m.pawn == pawn));
    }

    // A returning master cancels the vacancy they left. Over the cap means a replacement already used it up: the returning master
    // keeps their place and the newest replacement is taken off the roster, becoming an ordinary world pawn.
    private void SettleReturn(FactionData data, RosterMaster entry)
    {
        if (data.ActiveCount <= data.rosterCap)
        {
            data.CancelVacancy();
            return;
        }
        while (data.ActiveCount > data.rosterCap)
        {
            var surplus = data.Masters.LastOrDefault(m => m != entry && m.Active);
            if (surplus == null) break;
            RemoveMaster(data, surplus.pawn);
        }
    }

    /// <summary>
    /// Brings every roster up to date: masters who died, joined another faction or were captured leave it, released ones come
    /// back, due replacements are made, defeated factions lose their roster, and specialists without one build it.
    /// </summary>
    public void MaintainRosters()
    {
        int now = Find.TickManager.TicksGame;
        var present = new HashSet<int>();
        foreach (var faction in Find.FactionManager.AllFactionsListForReading.ToList())
        {
            present.Add(faction.loadID);
            var data = Get(faction);
            if (data == null) continue;
            if (faction.defeated)
            {
                DropRoster(data);
                continue;
            }
            foreach (var master in data.Masters.ToList()) Review(data, master, faction);
            EnsureRoster(faction);
            Refill(faction, data, now);
        }
        foreach (var data in factions.ToList())
            if (!present.Contains(data.factionLoadId)) DropRoster(data);
    }

    private void Review(FactionData data, RosterMaster master, Faction faction)
    {
        var p = master.pawn;
        if (p == null || p.Dead || p.Discarded || p.Destroyed) MasterLeft(p, RosterLeaveReason.Died);
        else if (p.Faction != faction) MasterLeft(p, RosterLeaveReason.Joined);
        // A released prisoner stays a prisoner until they walk off the map, but is already on their way home.
        else if (p.IsPrisoner && !p.guest.Released) MasterLeft(p, RosterLeaveReason.Prisoner);
        else if (master.held) MasterReturned(data, master);
    }

    // One new master per due vacancy, while the roster is below its cap. A due vacancy is used up either way.
    private void Refill(Faction faction, FactionData data, int now)
    {
        for (int i = data.Vacancies.Count - 1; i >= 0; i--)
        {
            if (data.Vacancies[i] > now) continue;
            data.RemoveVacancyAt(i);
            if (data.ActiveCount >= data.rosterCap) continue;
            var pawn = GenerateMaster(faction);
            if (pawn != null) AddMaster(data, pawn);
        }
    }

    /// <summary>
    /// Takes every master off a defeated or vanished faction's roster for good: they lose cleanup protection and are no longer
    /// credited. Items that name them and traditions copied from them stay as they are.
    /// </summary>
    private void DropRoster(FactionData data)
    {
        data.rosterBuilt = true;
        data.ClearVacancies();
        foreach (var master in data.Masters.ToList()) MasterLeft(master.pawn, RosterLeaveReason.FactionDefeated);
    }
}

/// <summary>Which masters are former roster masters the player enslaved, and the faction they were taken from.</summary>
internal static class EnslavedMasters
{
    /// <summary>The faction the master was enslaved from, or null when the pawn is not an enslaved master.</summary>
    public static Faction HomeOf(Pawn pawn)
    {
        var trait = MakersMarkTraitDefOf.MakersMark_MasterCraftsman;
        if (pawn == null || !pawn.IsSlave || trait == null || pawn.story?.traits?.HasTrait(trait) != true) return null;
        var home = pawn.SlaveFaction;
        return home != null && !home.IsPlayer ? home : null;
    }
}

/// <summary>
/// Imprisoning a slave hands them back to the faction they were enslaved from (as a prisoner). An enslaved master who goes back
/// that way rejoins its roster; being held, the next roster check marks them held as with any captured master.
/// </summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction), new[] { typeof(Faction), typeof(Pawn) })]
public static class Patch_Pawn_SetFaction_SlaveReturns
{
    public static void Prefix(Pawn __instance, Faction newFaction, out bool __state) =>
        __state = newFaction != null && EnslavedMasters.HomeOf(__instance) == newFaction;

    public static void Postfix(Pawn __instance, Faction newFaction, bool __state)
    {
        if (__state) MakersMarkWorld.Current?.MasterRejoined(__instance, newFaction);
    }
}

/// <summary>
/// An emancipated slave walks off the map and, in vanilla, stays in the player's faction as a world pawn. An emancipated master
/// goes home instead: back to the faction they were enslaved from, and onto its roster.
/// </summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.ExitMap))]
public static class Patch_Pawn_ExitMap_FreedMasterGoesHome
{
    public static void Prefix(Pawn __instance, out Faction __state) =>
        __state = __instance.guest?.Released == true ? EnslavedMasters.HomeOf(__instance) : null;

    public static void Postfix(Pawn __instance, Faction __state)
    {
        if (__state == null || __instance.Dead || __instance.Discarded || __state.defeated) return;
        if (__instance.Faction != __state) __instance.SetFaction(__state);
        MakersMarkWorld.Current?.MasterRejoined(__instance, __state);
    }
}

/// <summary>A faction added during play rolls its specialty and builds its roster at once. World generation is left to the first tick.</summary>
[HarmonyPatch(typeof(FactionManager), nameof(FactionManager.Add))]
public static class Patch_FactionManager_Add
{
    public static void Postfix(Faction faction)
    {
        // Factions made during world generation or loading wait for the first tick, so generating masters here cannot change
        // the world a seed makes.
        if (Current.ProgramState != ProgramState.Playing) return;
        var world = MakersMarkWorld.Current;
        if (world == null) return;
        world.Get(faction);
        world.EnsureRoster(faction);
    }
}
