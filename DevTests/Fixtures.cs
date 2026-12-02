using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MakersMark.DevTests;

// Shared setup and readers for the cases. Expected values are English literals from the Keyed file and the runner's colony
// name, so a case run in another language fails on purpose.
public static class Fixtures
{
    public const string ColonyFaction = "Maker's Mark Test Colony";

    /// <summary>The item's info card lines from comps and the thing itself, label to value.</summary>
    public static Dictionary<string, string> Card(Thing thing)
    {
        var lines = new Dictionary<string, string>();
        foreach (var entry in thing.SpecialDisplayStats())
            lines[entry.LabelCap.ToString()] = entry.ValueString;
        return lines;
    }

    public static string Line(Dictionary<string, string> card, string label) => card.TryGetValue(label, out var v) ? v : null;

    // The work type that takes bills at a crafting spot, read from the work giver rather than assumed.
    public static WorkTypeDef CraftingSpotWork() =>
        DefDatabase<WorkGiverDef>.AllDefsListForReading.First(w => w.fixedBillGiverDefs != null && w.fixedBillGiverDefs.Any(d => d.defName == "CraftingSpot")).workType;

    /// <summary>Runs vanilla's product step for a recipe as if <paramref name="worker"/> finished the bill.</summary>
    public static Thing Craft(string recipe, Pawn worker, Thing billGiver, ThingDef stuff, int stuffCount)
    {
        var ingredient = ThingMaker.MakeThing(stuff);
        ingredient.stackCount = stuffCount;
        var products = GenRecipe.MakeRecipeProducts(DefDatabase<RecipeDef>.GetNamed(recipe), worker, new List<Thing> { ingredient }, ingredient,
            (IBillGiver)billGiver, null, null, null).ToList();
        return products.Single();
    }

    /// <summary>Every thing of a def on the map, carried and held ones included.</summary>
    public static List<Thing> AllOf(Map map, ThingDef def)
    {
        var all = new List<Thing>();
        ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForDef(def), all);
        return all.Distinct().ToList();
    }
}
