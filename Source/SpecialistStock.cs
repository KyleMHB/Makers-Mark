using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace MakersMark;

/// <summary>
/// The pattern for something a specialist faction's traders occasionally sell (licenses now, seals later): a rare roll per
/// stock generation, only for a faction that has a specialty, and only for a thing the colony still wants.
/// A subclass names the thing it sells and makes it. The chance is a field, so it is tuned where the generator is added to the
/// trader kinds (Patches/LicenseStock.xml). A trader with no faction (orbital) never gets one.
/// </summary>
public abstract class StockGenerator_Specialist : StockGenerator
{
    /// <summary>The chance, per stock generation, that this trader offers the thing.</summary>
    public float chance = 0.06f;

    /// <summary>The def this generator sells.</summary>
    protected abstract ThingDef StockDef { get; }

    /// <summary>
    /// Makes what the faction offers, or nothing. Called only when the faction is a specialist and the roll succeeded.
    /// Items must not be destroyed on being bought: do the effect when the player uses the item.
    /// </summary>
    protected abstract IEnumerable<Thing> MakeStock(Faction faction, Tradition specialty);

    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
    {
        if (faction == null || faction.IsPlayer || chance <= 0f) yield break;
        var specialty = MakersMarkWorld.Current?.SpecialtyOf(faction);
        if (specialty == null || !Rand.Chance(chance)) yield break;
        foreach (var thing in MakeStock(faction, specialty))
            if (thing != null) yield return thing;
    }

    public override bool HandlesThingDef(ThingDef thingDef) => thingDef != null && thingDef == StockDef;
}

/// <summary>A specialist faction's trader sometimes sells its license, unless the colony already has that tradition.</summary>
public class StockGenerator_License : StockGenerator_Specialist
{
    protected override ThingDef StockDef => MakersMarkLicenseDefOf.MakersMark_License;

    protected override IEnumerable<Thing> MakeStock(Faction faction, Tradition specialty)
    {
        if (ColonyTraditions.Current?.Knows(specialty) == true) yield break;
        var license = CompLicense.Make(specialty);
        if (license != null) yield return license;
    }
}

/// <summary>
/// A specialist faction's quest rewards occasionally include its license. Added after the reward's own items are made and
/// counted in their value; skipped when the colony already knows the tradition or the license is disallowed for the quest.
/// </summary>
[HarmonyPatch(typeof(Reward_Items), nameof(Reward_Items.InitFromValue))]
public static class Patch_Reward_Items_License
{
    public static void Postfix(Reward_Items __instance, float rewardValue, RewardsGeneratorParams parms, ref float valueActuallyUsed)
    {
        var def = MakersMarkLicenseDefOf.MakersMark_License;
        var faction = parms.giverFaction;
        if (def == null || faction == null || faction.IsPlayer) return;
        if (!parms.disallowedThingDefs.NullOrEmpty() && parms.disallowedThingDefs.Contains(def)) return;
        var chance = def.GetCompProperties<CompProperties_License>()?.questRewardChance ?? 0f;
        if (chance <= 0f || !Rand.Chance(chance)) return;
        var specialty = MakersMarkWorld.Current?.SpecialtyOf(faction);
        if (specialty == null || ColonyTraditions.Current?.Knows(specialty) == true) return;
        var license = CompLicense.Make(specialty);
        if (license == null) return;
        __instance.items.Add(license);
        valueActuallyUsed = __instance.TotalMarketValue;
    }
}
