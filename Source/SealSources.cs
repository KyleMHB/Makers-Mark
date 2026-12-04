using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// Where seals come from besides trade, all built with <see cref="FactionSeals.Make(Faction, int)"/> and tuned in
/// <see cref="CompProperties_Seal"/> (Defs/SealDefs.xml). Trade only reaches friendly factions, so a faction that is always
/// hostile is reached through the carried and dropped seals.
/// </summary>
public static class SealSources
{
    public static CompProperties_Seal Props => MakersMarkSealDefOf.MakersMark_Seal?.GetCompProperties<CompProperties_Seal>();

    /// <summary>True when the faction is a specialist other than the player's, so it has seals to give.</summary>
    public static bool HasSeals(Faction faction) =>
        faction != null && !faction.IsPlayer && !faction.defeated && MakersMarkWorld.Current?.SpecialtyOf(faction) != null;

    /// <summary>
    /// Where the player can get this tradition's faction's seals, as one or two sentences for a tooltip: its traders and quests
    /// while it is not hostile (and gifts once allied), its masters, raid leaders and settlements while hostile, or nowhere once it is gone.
    /// Kept beside the sources it describes so the two change together.
    /// </summary>
    public static string HowToGet(Tradition tradition)
    {
        var faction = tradition.Faction;
        if (faction == null || faction.defeated) return "MakersMark_SealHintGone".Translate(tradition.factionName);
        if (faction.HostileTo(Faction.OfPlayer)) return "MakersMark_SealHintHostile".Translate(faction.Name);
        string text = "MakersMark_SealHintFriendly".Translate(faction.Name);
        if (faction.PlayerRelationKind == FactionRelationKind.Ally) text += " " + "MakersMark_SealHintAlly".Translate();
        return text;
    }

    /// <summary>The chance a gift from the faction holds seals: only an ally, whose goodwill is high, sends them.</summary>
    public static float GiftChance(Faction faction, CompProperties_Seal props)
    {
        if (!HasSeals(faction) || faction.HostileTo(Faction.OfPlayer)) return 0f;
        return faction.PlayerRelationKind == FactionRelationKind.Ally ? props.giftChanceAlly : 0f;
    }

    /// <summary>Adds the faction's seals to the gifts it is about to leave, at the set chance.</summary>
    public static void AddToGifts(Faction faction, List<Thing> gifts)
    {
        var props = Props;
        if (props == null || gifts == null) return;
        var chance = GiftChance(faction, props);
        if (chance <= 0f || !Rand.Chance(chance)) return;
        var seals = FactionSeals.Make(faction, props.giftCount.RandomInRange);
        if (seals != null) gifts.Add(seals);
    }

    /// <summary>
    /// Hostile specialists' raid groups: their roster masters and their strongest raider may carry a seal, which drops with them
    /// when they fall.
    /// </summary>
    public static void AddToGroup(Faction faction, List<Pawn> pawns)
    {
        var props = Props;
        if (props == null || pawns.NullOrEmpty() || !HasSeals(faction) || !faction.HostileTo(Faction.OfPlayer)) return;
        var world = MakersMarkWorld.Current;
        var members = pawns.Where(p => p != null && p.Faction == faction && p.inventory != null).ToList();
        foreach (var master in members.Where(world.IsRosterMaster))
            if (Rand.Chance(props.hostileMasterCarryChance)) Carry(master, faction, props);
        var leader = members.Where(p => !world.IsRosterMaster(p)).OrderByDescending(p => p.kindDef.combatPower).FirstOrDefault();
        if (leader != null && Rand.Chance(props.hostileLeaderCarryChance)) Carry(leader, faction, props);
    }

    private static void Carry(Pawn pawn, Faction faction, CompProperties_Seal props)
    {
        if (pawn.inventory.innerContainer.Any(t => FactionSeals.IsSealOf(t, faction.loadID))) return;
        var seals = FactionSeals.Make(faction, props.carryCount.RandomInRange);
        if (seals != null && !pawn.inventory.innerContainer.TryAdd(seals)) seals.Destroy();
    }

    /// <summary>
    /// Leaves seals lying inside a settlement of a specialist faction, for whoever takes the settlement. Only a hostile faction's:
    /// a settlement is entered as an attack when its faction is hostile, and a friendly one's seals are not there for the taking.
    /// </summary>
    public static void DropInSettlement(Map map, Faction faction, CellRect rect)
    {
        var props = Props;
        if (props == null || map == null || !HasSeals(faction) || !faction.HostileTo(Faction.OfPlayer) || !Rand.Chance(props.settlementDropChance)) return;
        var cells = rect.Cells.Where(c => c.InBounds(map) && c.Standable(map) && c.GetFirstItem(map) == null).ToList();
        var cell = cells.Where(c => c.Roofed(map)).RandomElementWithFallback(cells.RandomElementWithFallback(rect.CenterCell));
        var seals = FactionSeals.Make(faction, props.settlementDropCount.RandomInRange);
        if (seals == null) return;
        if (!GenPlace.TryPlaceThing(seals, cell, map, ThingPlaceMode.Near)) seals.Destroy();
    }
}

/// <summary>A specialist faction's quest rewards occasionally include a few of its seals, counted in the reward's value.</summary>
[HarmonyPatch(typeof(Reward_Items), nameof(Reward_Items.InitFromValue))]
public static class Patch_Reward_Items_Seal
{
    public static void Postfix(Reward_Items __instance, RewardsGeneratorParams parms, ref float valueActuallyUsed)
    {
        var def = MakersMarkSealDefOf.MakersMark_Seal;
        var props = SealSources.Props;
        var faction = parms.giverFaction;
        if (def == null || props == null || !SealSources.HasSeals(faction)) return;
        if (!parms.disallowedThingDefs.NullOrEmpty() && parms.disallowedThingDefs.Contains(def)) return;
        if (props.questRewardChance <= 0f || !Rand.Chance(props.questRewardChance)) return;
        var seals = FactionSeals.Make(faction, props.questRewardCount.RandomInRange);
        if (seals == null) return;
        __instance.items.Add(seals);
        valueActuallyUsed = __instance.TotalMarketValue;
    }
}

/// <summary>Goodwill gifts from a visiting friendly or allied specialist may include its seals.</summary>
[HarmonyPatch(typeof(VisitorGiftForPlayerUtility), nameof(VisitorGiftForPlayerUtility.GenerateGifts))]
public static class Patch_VisitorGift_Seal
{
    public static void Postfix(Faction faction, List<Thing> __result) => SealSources.AddToGifts(faction, __result);
}

/// <summary>Raid and settlement-defender groups of a hostile specialist: the master and the leader may carry a seal.</summary>
[HarmonyPatch(typeof(PawnGroupKindWorker), nameof(PawnGroupKindWorker.GeneratePawns), new[] { typeof(PawnGroupMakerParms), typeof(PawnGroupMaker), typeof(bool) })]
public static class Patch_PawnGroup_Seal
{
    public static void Postfix(PawnGroupMakerParms parms, List<Pawn> __result)
    {
        if (parms?.faction != null) SealSources.AddToGroup(parms.faction, __result);
    }
}

/// <summary>An attacked settlement of a specialist faction has seals lying inside it.</summary>
[HarmonyPatch(typeof(GenStep_Settlement), "ScatterAt")]
public static class Patch_GenStep_Settlement_Seal
{
    public static void Postfix(Map map, GenStep_Settlement __instance)
    {
        var faction = __instance.overrideFaction ?? map.ParentFaction;
        if (faction == null || faction.IsPlayer) return;
        if (!MapGenerator.TryGetVar<CellRect>(GenStep_Settlement.RectVarName, out var rect)) return;
        SealSources.DropInSettlement(map, faction, rect);
    }
}
