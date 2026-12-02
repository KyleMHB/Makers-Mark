using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MakerRecord;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

[DefOf]
public static class MakersMarkTraitDefOf
{
    public static TraitDef MakersMark_MasterCraftsman;

    static MakersMarkTraitDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkTraitDefOf)); }
}

/// <summary>
/// Master rosters: each specialist faction keeps 1-3 named master craftsmen as real world pawns. They are protected from
/// world-pawn cleanup, credited on the faction's gear in its specialty, and can turn up in its raids and caravans.
/// Membership changes go through <see cref="AddMaster"/> and <see cref="RemoveMaster"/>.
/// </summary>
public sealed partial class MakersMarkWorld
{
    /// <summary>How often rosters are built for new specialists and cleared of masters who died or left.</summary>
    public const int RosterInterval = 2500;

    public const int MinRoster = 1, MaxRoster = 3, MinCrafting = 14, MaxCrafting = 18;

    // Every roster pawn, for the cleanup check that runs on each world pawn. Rebuilt when membership changes.
    private HashSet<Pawn> rosterPawns;
    private bool rostersChecked;

    partial void TickRoster()
    {
        if (rostersChecked && Find.TickManager.TicksGame % RosterInterval != 0) return;
        rostersChecked = true;
        MaintainRosters();
    }

    /// <summary>Clears masters who died, were discarded or left their faction, then builds the roster of any specialist without one.</summary>
    public void MaintainRosters()
    {
        foreach (var faction in Find.FactionManager.AllFactionsListForReading.ToList())
        {
            var data = Get(faction);
            if (data == null) continue;
            foreach (var master in data.Masters.Where(m => !StillOnRoster(m.pawn, faction)).ToList())
                RemoveMaster(data, master.pawn);
            EnsureRoster(faction);
        }
    }

    private static bool StillOnRoster(Pawn pawn, Faction faction) =>
        pawn != null && !pawn.Discarded && !pawn.Destroyed && !pawn.Dead && pawn.Faction == faction;

    /// <summary>Builds the faction's first roster, once. Does nothing for a faction without a specialty.</summary>
    public void EnsureRoster(Faction faction)
    {
        var data = Get(faction);
        if (data?.specialty == null || data.rosterBuilt) return;
        // Set first: generating a master generates gear, which reaches the stamp hook and could look here again.
        data.rosterBuilt = true;
        Rand.PushState(Gen.HashCombineInt(Gen.HashCombineInt(world.info.Seed, faction.loadID), 0x4D4D5253));
        try { data.rosterCap = Rand.RangeInclusive(MinRoster, MaxRoster); }
        finally { Rand.PopState(); }
        for (int i = data.Masters.Count; i < data.rosterCap; i++)
        {
            var pawn = GenerateMaster(faction);
            if (pawn != null) AddMaster(data, pawn);
        }
    }

    /// <summary>A new master of the faction: a world pawn with the trait and high Crafting. Not yet on a roster.</summary>
    public static Pawn GenerateMaster(Faction faction)
    {
        var kind = faction.def.basicMemberKind
            ?? faction.def.pawnGroupMakers?.SelectMany(g => g.options).Select(o => o.kind).FirstOrDefault(k => k.RaceProps.Humanlike);
        if (kind == null) return null;
        var trait = MakersMarkTraitDefOf.MakersMark_MasterCraftsman;
        var request = new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true)
        {
            ForcedTraits = new[] { trait },
            AllowedDevelopmentalStages = DevelopmentalStage.Adult,
            ValidatorPreGear = p => p.skills != null && !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled,
        };
        var pawn = PawnGenerator.GeneratePawn(request);
        if (!pawn.story.traits.HasTrait(trait)) pawn.story.traits.GainTrait(new Trait(trait, 0, true));
        var crafting = pawn.skills.GetSkill(SkillDefOf.Crafting);
        crafting.Level = Rand.RangeInclusive(MinCrafting, MaxCrafting);
        crafting.passion = Passion.Major;
        if (!pawn.IsWorldPawn()) Find.WorldPawns.PassToWorld(pawn);
        return pawn;
    }

    /// <summary>Puts the pawn on the faction's roster with a copy of its tradition. From then on cleanup keeps the pawn.</summary>
    public void AddMaster(FactionData data, Pawn pawn)
    {
        if (data.Masters.Any(m => m.pawn == pawn)) return;
        data.AddEntry(new RosterMaster(pawn, Copy(data.specialty)));
        rosterPawns = null;
    }

    /// <summary>Takes the pawn off the roster. Cleanup no longer keeps it, and new gear no longer credits it.</summary>
    public bool RemoveMaster(FactionData data, Pawn pawn)
    {
        if (!data.RemoveEntry(pawn)) return false;
        rosterPawns = null;
        return true;
    }

    /// <summary>The faction's roster, empty when it has none.</summary>
    public IReadOnlyList<RosterMaster> MastersOf(Faction faction) => Get(faction)?.Masters ?? (IReadOnlyList<RosterMaster>)Array.Empty<RosterMaster>();

    /// <summary>True when the pawn is on any faction's roster.</summary>
    public bool IsRosterMaster(Pawn pawn)
    {
        if (pawn == null) return false;
        rosterPawns ??= new HashSet<Pawn>(All.SelectMany(d => d.Masters).Select(m => m.pawn).Where(p => p != null));
        return rosterPawns.Contains(pawn);
    }

    /// <summary>The roster entry for the pawn, or null when it is on none.</summary>
    public RosterMaster RosterEntryOf(Pawn pawn) =>
        IsRosterMaster(pawn) ? All.SelectMany(d => d.Masters).FirstOrDefault(m => m.pawn == pawn) : null;

    private static Tradition Copy(Tradition t) => new Tradition
    {
        factionLoadId = t.factionLoadId, factionName = t.factionName, category = t.category,
        bonusDefName = t.bonusDefName, percent = t.percent, techLevel = t.techLevel,
    };
}

/// <summary>Credits a specialist faction's gear in its specialty to one of its roster masters, and puts masters in its groups.</summary>
[StaticConstructorOnStartup]
public static class MasterRoster
{
    /// <summary>Where crediting runs among the stamp contributors: before <see cref="GearTagger.Order"/>.</summary>
    public const int CreditOrder = 20;

    /// <summary>The chance a raid, caravan or other pawn group of the faction brings one of its free masters.</summary>
    public static float GroupChance = 0.15f;

    static MasterRoster()
    {
        MakerStampHook.Add(Credit, CreditOrder);
    }

    /// <summary>
    /// Names a roster master as the maker of a specialist faction's generated or traded gear in its specialty. Gear a pawn
    /// actually crafted keeps its crafter. The master is picked from the item's id, so the game's random numbers are untouched.
    /// </summary>
    public static void Credit(MakerStamp stamp)
    {
        if (stamp.Crafter != null || stamp.Faction == null || stamp.Thing == null) return;
        var data = MakersMarkWorld.Current?.Get(stamp.Faction);
        if (data?.specialty == null || !data.specialty.AppliesTo(stamp.Thing.def)) return;
        var living = data.Masters.Where(m => m.pawn != null && !m.pawn.Dead && !m.pawn.Discarded).ToList();
        if (living.Count == 0) return;
        var master = living[Math.Abs(stamp.Thing.thingIDNumber) % living.Count].pawn;
        stamp.MakerName = master.Name?.ToStringFull ?? master.LabelShort;
    }

    // The pawn group being generated when the chance was last rolled, and whether it came up.
    private static List<Pawn> rolledGroup;
    private static bool groupWantsMaster;

    /// <summary>
    /// While a pawn group (raid, caravan, settlement) is generated, returns one of the faction's free masters, redressed for the
    /// request, in place of a new pawn: at most once per group, at <see cref="GroupChance"/>. This is how vanilla reuses world pawns.
    /// </summary>
    public static Pawn TakeMasterFor(PawnGenerationRequest request)
    {
        var groups = PawnGroupKindWorker.pawnsBeingGeneratedNow;
        if (groups.Count == 0 || request.ForceGenerateNewPawn || request.Faction == null || request.KindDef == null || request.KindDef.trader) return null;
        if ((request.AllowedDevelopmentalStages & DevelopmentalStage.Adult) == 0) return null;
        var world = MakersMarkWorld.Current;
        if (world == null) return null;
        var masters = world.MastersOf(request.Faction);
        if (masters.Count == 0) return null;
        var group = groups[groups.Count - 1];
        if (group.Any(world.IsRosterMaster)) return null;
        if (!ReferenceEquals(group, rolledGroup))
        {
            rolledGroup = group;
            groupWantsMaster = Rand.Chance(GroupChance);
        }
        if (!groupWantsMaster) return null;
        var master = masters.Select(m => m.pawn).FirstOrDefault(p => p != null && p.def == request.KindDef.race && !p.Dead && !p.Downed
            && Find.WorldPawns.GetSituation(p) == WorldPawnSituation.Free
            && !(request.MustBeCapableOfViolence && p.WorkTagIsDisabled(WorkTags.Violent)));
        if (master == null) return null;
        groupWantsMaster = false;
        PawnGenerator.RedressPawn(master, request);
        Find.WorldPawns.RemovePawn(master);
        return master;
    }
}

[HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
public static class Patch_PawnGenerator_GeneratePawn
{
    public static bool Prefix(PawnGenerationRequest request, ref Pawn __result)
    {
        var master = MasterRoster.TakeMasterFor(request);
        if (master == null) return true;
        __result = master;
        return false;
    }
}

/// <summary>Keeps living roster masters through world-pawn cleanup, wherever they have been since.</summary>
[HarmonyPatch(typeof(WorldPawnGC), "GetCriticalPawnReason")]
public static class Patch_WorldPawnGC_GetCriticalPawnReason
{
    public const string Reason = "MakersMarkRosterMaster";

    public static void Postfix(Pawn pawn, ref string __result)
    {
        if (__result == null && !pawn.Discarded && !pawn.Dead && MakersMarkWorld.Current?.IsRosterMaster(pawn) == true)
            __result = Reason;
    }
}
