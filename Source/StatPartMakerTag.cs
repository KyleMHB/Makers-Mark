using System.Collections.Generic;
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

/// <summary>
/// A note in a derived melee stat's breakdown. Melee damage per second and average armour penetration are worked out from each
/// attack's figures, which already carry the tags, and vanilla lists no factors for them, so the tags were invisible there.
/// The note changes nothing; it only says the tags are in the figures above it. Added by <c>Patches/MakerTagStats.xml</c>.
/// </summary>
public class StatPart_MakerTagNote : StatPart
{
    /// <summary>The stats feeding the derived stat whose tags the note names, such as melee damage and cooldown for DPS.</summary>
    public List<StatDef> stats = new List<StatDef>();

    /// <summary>True when the note also names a tag on melee armour penetration, which has no stat.</summary>
    public bool meleePenetration;

    public override void TransformValue(StatRequest req, ref float val) { }

    public override string ExplanationPart(StatRequest req)
    {
        var comp = req.HasThing ? CompMakerTags.Of(req.Thing) : null;
        if (comp == null || comp.Tags.Count == 0) return null;
        var parts = new List<string>();
        foreach (var stat in stats)
        {
            float factor = comp.FactorFor(stat, wearer: false);
            if (factor != 1f) parts.Add(Effect(LabelOf(stat), factor));
        }
        if (meleePenetration)
        {
            float factor = comp.MeleePenetrationFactor();
            if (factor != 1f) parts.Add(Effect("MakersMark_NotePenetration".Translate(), factor));
        }
        return parts.Count == 0 ? null : "MakersMark_TagIncluded".Translate("MakersMark_TagsLabel".Translate(), string.Join(", ", parts)).Resolve();
    }

    private static string Effect(string label, float factor) => "MakersMark_NoteEffect".Translate(label, factor.ToString("0.###")).Resolve();

    private static string LabelOf(StatDef stat)
    {
        if (stat == StatDefOf.MeleeWeapon_DamageMultiplier) return "MakersMark_NoteDamage".Translate();
        if (stat == StatDefOf.MeleeWeapon_CooldownMultiplier) return "MakersMark_NoteCooldown".Translate();
        return stat.label;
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
