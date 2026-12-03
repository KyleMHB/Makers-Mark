using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// Roster masters who are on offer: free to be taken by a joiner quest, or travelling with a trade caravan to be hired. A
/// master who is taken this way joins the player, which takes them off their faction's roster (the SetFaction postfix below).
/// </summary>
public static class FreeMasters
{
    /// <summary>The master is on their roster, working for it, not held, and sitting in the world pawn pool ready to be redressed.</summary>
    public static bool IsFree(Pawn p) =>
        p != null && !p.Dead && !p.Discarded && !p.IsPrisoner && p.RaceProps.Humanlike && p.DevelopmentalStage == DevelopmentalStage.Adult
        && Find.WorldPawns.GetSituation(p) == WorldPawnSituation.Free && !MasterOffers.IsForHire(p);

    public static IEnumerable<Pawn> Of(Faction faction)
    {
        if (faction == null || faction.IsPlayer || faction.defeated) return Enumerable.Empty<Pawn>();
        var roster = MakersMarkWorld.Current?.MastersOf(faction);
        if (roster == null) return Enumerable.Empty<Pawn>();
        return roster.Where(m => m.Active && m.pawn.Faction == faction && IsFree(m.pawn)).Select(m => m.pawn);
    }

    /// <summary>Every free master of every faction.</summary>
    public static IEnumerable<Pawn> All() =>
        Find.FactionManager.AllFactionsListForReading.SelectMany(Of);
}

/// <summary>
/// Which masters a trade caravan is offering for hire. Saved, so a caravan that is on the map over a save still offers them.
/// A master is only "for hire" while out of the world pawn pool and not the player's: once the caravan leaves, or the colony
/// hires them, the mark means nothing and is dropped.
/// </summary>
public sealed class MasterOffers : WorldComponent
{
    public const int PruneInterval = 2500;

    private List<Pawn> forHire = new List<Pawn>();

    public MasterOffers(World world) : base(world) { }

    public static MasterOffers Current => Find.World?.GetComponent<MasterOffers>();

    /// <summary>True for a master a caravan is offering right now.</summary>
    public static bool IsForHire(Pawn pawn)
    {
        if (pawn == null || pawn.Faction == null || pawn.Faction.IsPlayer || pawn.IsWorldPawn()) return false;
        var offers = Current;
        return offers != null && offers.forHire.Contains(pawn);
    }

    /// <summary>
    /// Takes the master out of the world pawn pool and marks them for hire. Whoever calls this hands them to the caravan
    /// group at once, which spawns them.
    /// </summary>
    public static void Offer(Pawn pawn)
    {
        var offers = Current;
        if (offers == null || pawn == null) return;
        Find.WorldPawns.RemovePawn(pawn);
        if (!offers.forHire.Contains(pawn)) offers.forHire.Add(pawn);
    }

    public override void WorldComponentTick()
    {
        if (Find.TickManager.TicksGame % PruneInterval != 0) return;
        // Left the caravan (back in the world), dead, or hired: nothing to remember. A master that was never spawned (the
        // caravan was cancelled after the offer) goes back to the world so cleanup and the roster can see them again.
        foreach (var p in forHire.ToList())
        {
            if (p == null || p.Discarded || p.Dead || p.IsWorldPawn() || p.Faction == null || p.Faction.IsPlayer) forHire.Remove(p);
            else if (!p.Spawned && !p.IsCaravanMember() && p.ParentHolder == null)
            {
                Find.WorldPawns.PassToWorld(p);
                forHire.Remove(p);
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref forHire, "makersMarkForHire", LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) forHire = (forHire ?? new List<Pawn>()).Where(p => p != null).ToList();
    }
}

/// <summary>
/// A specialist faction's trade caravan occasionally brings one of the faction's free masters, to hire or buy like a slave. The
/// chance is per caravan stock generation (Patches/MasterStock.xml). Settlements never offer one: their stock is thrown away
/// when it refreshes, and a master must not be lost with it.
/// </summary>
public class StockGenerator_MasterForHire : StockGenerator_Specialist
{
    protected override ThingDef StockDef => null;

    // The pawn is made tradeable by the Tradeable patch below, not by the trader kind's willingness to trade humans.
    public override bool HandlesThingDef(ThingDef thingDef) => false;

    protected override IEnumerable<Thing> MakeStock(Faction faction, Tradition specialty)
    {
        if (trader == null || faction.def.caravanTraderKinds == null || !faction.def.caravanTraderKinds.Contains(trader)) yield break;
        var master = FreeMasters.Of(faction).RandomElementWithFallback();
        if (master == null) yield break;
        MasterOffers.Offer(master);
        yield return master;
    }
}

/// <summary>A master offered for hire is a chattel of the caravan, like a slave, so the trade window lists them.</summary>
[HarmonyPatch(typeof(TraderCaravanUtility), nameof(TraderCaravanUtility.GetTraderCaravanRole))]
public static class Patch_TraderCaravanUtility_GetTraderCaravanRole
{
    public static void Postfix(Pawn p, ref TraderCaravanRole __result)
    {
        if (__result == TraderCaravanRole.Guard && MasterOffers.IsForHire(p)) __result = TraderCaravanRole.Chattel;
    }
}

/// <summary>The trader will deal in a master it offers, even though its stock generators do not handle humans.</summary>
[HarmonyPatch(typeof(Tradeable), nameof(Tradeable.TraderWillTrade), MethodType.Getter)]
public static class Patch_Tradeable_TraderWillTrade
{
    public static void Postfix(Tradeable __instance, ref bool __result)
    {
        if (!__result && __instance.HasAnyThing && __instance.AnyThing is Pawn pawn && MasterOffers.IsForHire(pawn)) __result = true;
    }
}

/// <summary>A hired master was never a slave: drop the "freed from slavery" mood that buying a pawn gives.</summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.PreTraded))]
public static class Patch_Pawn_PreTraded_Hire
{
    public static void Prefix(Pawn __instance, TradeAction action, out bool __state)
    {
        __state = action == TradeAction.PlayerBuys && MasterOffers.IsForHire(__instance);
    }

    public static void Postfix(Pawn __instance, bool __state)
    {
        if (__state) __instance.needs?.mood?.thoughts?.memories?.RemoveMemoriesOfDef(ThoughtDefOf.FreedFromSlavery);
    }
}

/// <summary>
/// A master who joins the colony, by quest, hire, recruiting or any other route, has left their faction's roster. This runs after
/// the teach-on-join prefix (ColonyTraditions.cs), which needs the roster entry, so the colony learns the tradition first.
/// </summary>
[HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction), new[] { typeof(Faction), typeof(Pawn) })]
public static class Patch_Pawn_SetFaction_LeaveRoster
{
    public static void Postfix(Pawn __instance, Faction newFaction)
    {
        if (newFaction == null || !newFaction.IsPlayer) return;
        var world = MakersMarkWorld.Current;
        if (world != null && world.IsRosterMaster(__instance)) world.MasterLeft(__instance, RosterLeaveReason.Joined);
    }
}
