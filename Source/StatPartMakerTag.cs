using HarmonyLib;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>
/// Applies an item's tradition tags to a stat. Added to every stat a trait can change by <c>Patches/MakerTagStats.xml</c>: a
/// stat with no parts is cached for good per thing, so the part has to exist when defs load. An item's own tags change its own
/// stats; the tags on a pawn's worn apparel that are marked <see cref="CraftBonusDef.wearer"/> change the pawn's.
/// </summary>
public class StatPart_MakerTag : StatPart
{
    public override void TransformValue(StatRequest req, ref float val)
    {
        float factor = FactorFor(req);
        if (factor != 1f) val *= factor;
    }

    public override string ExplanationPart(StatRequest req)
    {
        float factor = FactorFor(req);
        return factor == 1f ? null : "MakersMark_TagStatPart".Translate(factor.ToString("0.###")).Resolve();
    }

    private float FactorFor(StatRequest req)
    {
        if (!req.HasThing) return 1f;
        if (req.Thing is Pawn pawn)
        {
            float worn = 1f;
            if (pawn.apparel != null)
                foreach (var apparel in pawn.apparel.WornApparel)
                    worn *= CompMakerTags.Of(apparel)?.FactorFor(parentStat, wearer: true) ?? 1f;
            return worn;
        }
        return CompMakerTags.Of(req.Thing)?.FactorFor(parentStat, wearer: false) ?? 1f;
    }
}

/// <summary>Melee armour penetration has no stat of its own, so a tag on it changes the number the game works out for a swing.</summary>
[HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedArmorPenetration), new[] { typeof(Tool), typeof(Pawn), typeof(Thing), typeof(HediffComp_VerbGiver) })]
public static class Patch_VerbProperties_AdjustedArmorPenetration
{
    public static void Postfix(Thing equipment, ref float __result)
    {
        if (equipment == null) return;
        float factor = CompMakerTags.Of(equipment)?.MeleePenetrationFactor() ?? 1f;
        if (factor != 1f) __result *= factor;
    }
}
